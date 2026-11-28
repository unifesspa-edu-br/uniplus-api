namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Modalidade de concorrência — a entidade mais rica do módulo Configuração
/// (UNI-REQ-0011): modela o sistema de cotas da legislação brasileira de ações
/// afirmativas (Lei 12.711/2012, atual. Lei 14.723/2023). Descreve a natureza
/// jurídica da modalidade, como suas vagas se compõem, para onde vagas ociosas
/// remanejam e o que fazer com o candidato quando indeferido. Dado institucional
/// sem PII (LGPD inaplicável).
/// </summary>
/// <remarks>
/// <para>O <see cref="Codigo"/> (value object <see cref="CodigoModalidade"/>) é a
/// chave natural, único entre modalidades vivas (índice único parcial
/// <c>WHERE is_deleted = false</c>) e <b>imutável</b>: o comando de atualização
/// não o aceita — a cascata de remanejamento e as referências de composição
/// apontam para modalidades por código, e renomear quebraria a integridade
/// referencial intra-banco. A unicidade é checada pelo handler (com proteção de
/// corrida via índice).</para>
/// <para>As invariantes de coerência (natureza↔remanejamento, composição
/// RetiradaDeOutraModalidade⟺origem, parâmetros por regra, ação de indeferimento) moram na factory
/// <see cref="Criar"/>/<see cref="Atualizar"/>. A integridade referencial (todos
/// os códigos referenciados existem vivos; bloqueio de remoção quando referenciada)
/// exige consulta ao banco e mora no handler via repositório.</para>
/// <para>A remoção é sempre soft-delete; nunca bloqueada por snapshot-copy de
/// Seleção (ADR-0061), apenas por referência intra-banco viva (outra modalidade
/// viva que a aponte como origem ou destino/par/fallback) — ou por ser uma
/// modalidade do catálogo legal fixo.</para>
/// <para>As 12 modalidades do <b>catálogo legal fixo</b>
/// (<see cref="CodigoModalidade.CodigosLegaisFixos"/>) são cadastro só na forma: a
/// estrutura de vagas de cada uma vem de norma — a Lei 12.711/2012 (red. Lei
/// 14.723/2023) ou a resolução institucional que reserva a vaga de pessoa com
/// deficiência —, não da universidade. Nelas <see cref="Atualizar"/> aceita apenas
/// <see cref="Nome"/>, <see cref="Descricao"/> e <see cref="BaseLegal"/>; os handlers recusam removê-las e recusam cadastrar os
/// seus códigos. Alterar a estrutura exige mudança no seed e migração — o mesmo canal
/// que as criou.</para>
/// </remarks>
public sealed class Modalidade : SoftDeletableEntity, IAuditableEntity
{
    public CodigoModalidade Codigo { get; private set; } = null!;
    /// <summary>Nome da modalidade para apresentação; obrigatório, aparado e único entre as modalidades vivas.</summary>
    public string Nome { get; private set; } = null!;
    public string? Descricao { get; private set; }
    public NaturezaLegal NaturezaLegal { get; private set; }
    public ComposicaoVagas ComposicaoVagas { get; private set; }
    public string? ComposicaoOrigem { get; private set; }
    public RegraRemanejamento? RegraRemanejamento { get; private set; }
    public RemanejamentoParametros RemanejamentoParametros { get; private set; } = RemanejamentoParametros.Vazio;
    /// <summary>
    /// Quem concorre à modalidade: o predicado sobre os fatos do candidato que o enquadra nela
    /// (ADR-0144). A ampla concorrência é incondicional, sem cláusula; a cota da lei exige a opção
    /// pelas cotas em toda cláusula, e a ação afirmativa exige não tê-la feito, salvo a reserva de
    /// pessoa com deficiência, que não cita a opção e vale para quem optou pelas cotas (UNI-REQ-0142
    /// e UNI-REQ-0266).
    /// </summary>
    public PredicadoDnf RegraDeAplicabilidade { get; private set; } = null!;
    /// <summary>
    /// O que fazer com o candidato quando a comprovação da reserva é indeferida.
    /// <see langword="null"/> declara que esta modalidade não reclassifica — quem responde
    /// pelo destino é a consequência de indeferimento da exigência documental. Ver
    /// <see cref="Enums.AcaoQuandoIndeferido"/>.
    /// </summary>
    public AcaoQuandoIndeferido? AcaoQuandoIndeferido { get; private set; }
    public string? BaseLegal { get; private set; }

    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    // EF Core materialization
    private Modalidade()
    {
    }

    /// <summary>
    /// Cria uma nova Modalidade, acumulando toda violação independente em vez de
    /// parar na primeira. Valida o código (formato) e todas as invariantes de
    /// coerência de domínio (natureza↔remanejamento, RetiradaDeOutraModalidade⟺origem, parâmetros por
    /// regra, ação de indeferimento). Os enums chegam em <paramref name="declaracao"/> como códigos
    /// textuais (UPPER_SNAKE): a natureza e a composição de vagas aplicam default quando ausentes
    /// (AMPLA / RESTANTE_DAS_VAGAS_OFERTADAS); a regra de remanejamento e a ação quando indeferido
    /// são opcionais.
    /// </summary>
    /// <remarks>
    /// A factory <b>aceita</b> os 12 códigos do catálogo legal fixo — recusá-los é
    /// papel do cadastro (handler), não do domínio: o mesmo código válido pode
    /// legitimamente chegar aqui por outra via que não o endpoint de criação (ex.:
    /// reconstrução administrativa a partir do estado semeado). A unicidade do
    /// código e a integridade referencial dos códigos citados também são
    /// responsabilidade do handler, pois exigem consulta ao banco.
    /// </remarks>
    public static Result<Modalidade> Criar(string? codigo, DeclaracaoDaModalidade declaracao)
    {
        Result<CodigoModalidade> codigoResult = CodigoModalidade.Criar(codigo);
        Result<CamposResolvidosDaModalidade> camposResult = ValidacaoDosCamposDaModalidade.ValidarCampos(
            declaracao, codigoResult.IsSuccess ? codigoResult.Value : null);
        List<FieldError> recusas = RecusasDaCriacao(codigoResult, camposResult);

        return recusas.Count > 0
            ? Result<Modalidade>.ValidationFailure(recusas)
            : Result<Modalidade>.Success(NovaComOsCampos(codigoResult.Value!, camposResult.Value!));
    }

    private static List<FieldError> RecusasDaCriacao(
        Result<CodigoModalidade> codigo, Result<CamposResolvidosDaModalidade> campos)
    {
        List<FieldError> recusas = [];
        if (codigo.IsFailure)
        {
            recusas.Add(new("codigo", codigo.Error!));
        }

        if (campos.IsFailure)
        {
            recusas.AddRange(campos.Errors);
        }

        return recusas;
    }

    private static Modalidade NovaComOsCampos(CodigoModalidade codigo, CamposResolvidosDaModalidade campos)
    {
        Modalidade modalidade = new() { Codigo = codigo };
        modalidade.AplicarCampos(campos);
        return modalidade;
    }

    /// <summary>
    /// Atualiza os atributos editáveis da Modalidade. O <c>Codigo</c> e o <c>Id</c>
    /// são <b>imutáveis</b> — este método não os recebe nem os altera. Revalida
    /// todas as invariantes de coerência de domínio.
    /// </summary>
    /// <remarks>
    /// Sem recusa, muda o agregado; com recusa, devolve todas as de campo e as de coerência juntas e não muda nada.
    /// Numa modalidade do catálogo legal fixo, a guarda de <see cref="ConferirEdicaoPermitida(DeclaracaoDaModalidade)"/> decide antes
    /// de tudo, mesmo para quem chamar este método sem tê-la consultado.
    /// </remarks>
    public Result Atualizar(DeclaracaoDaModalidade declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);

        CamposValidadosDaModalidade validados = ValidacaoDosCamposDaModalidade.ValidarCamposIndependentes(declaracao);
        Result conferida = ConferirAtualizacao(validados);
        if (conferida.IsFailure)
        {
            return conferida;
        }

        AplicarCampos(validados.Campos);
        return Result.Success();
    }

    /// <summary>
    /// Numa modalidade do catálogo legal fixo (<see cref="ValueObjects.CodigoModalidade.EhLegalFixa"/>) só
    /// <c>Nome</c>, <c>Descricao</c> e <c>BaseLegal</c> são editáveis; divergência em qualquer outro campo
    /// devolve <c>EstruturaProtegidaNaoEditavel</c>. Não muda o agregado. A guarda só decide quando todos os
    /// campos da estrutura foram aceitos, porque compara a estrutura já resolvida com a gravada; com algum
    /// recusado ela não decide (devolve sucesso) e a recusa do campo é que vale.
    /// </summary>
    public Result ConferirEdicaoPermitida(DeclaracaoDaModalidade declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);

        return ConferirEdicaoPermitida(ValidacaoDosCamposDaModalidade.ValidarCamposIndependentes(declaracao));
    }

    private Result ConferirAtualizacao(CamposValidadosDaModalidade validados)
    {
        Result edicaoPermitida = ConferirEdicaoPermitida(validados);
        if (edicaoPermitida.IsFailure)
        {
            return edicaoPermitida;
        }

        List<FieldError> recusas = [.. validados.Recusas, .. CoerenciaDosCamposDaModalidade.ValidarCoerencia(validados, Codigo)];
        return recusas.Count > 0 ? Result.ValidationFailure(recusas) : Result.Success();
    }

    private Result ConferirEdicaoPermitida(CamposValidadosDaModalidade validados) =>
        Codigo.EhLegalFixa
        && !validados.Recusas.Any(ValidacaoDosCamposDaModalidade.RecusaDaEstrutura)
        && EstruturaDivergeDe(validados.Campos)
            ? Result.Failure(new DomainError(
                ModalidadeErrorCodes.EstruturaProtegidaNaoEditavel,
                "Esta modalidade pertence ao catálogo legal fixo e admite alteração apenas de "
                + "nome, descrição e base legal — natureza, composição, remanejamento, regra de aplicabilidade "
                + "e ação no indeferimento são fixados em lei."))
            : Result.Success();

    /// <summary>
    /// Indica se <paramref name="campos"/> altera algum atributo fora da lista de
    /// atributos editáveis do catálogo legal fixo. Essa lista enumera o que <b>pode</b> mudar
    /// (nome, descrição e base legal) — assim um atributo novo do agregado nasce protegido por
    /// omissão, em vez de desprotegido.
    /// </summary>
    private bool EstruturaDivergeDe(CamposResolvidosDaModalidade campos) =>
        campos.NaturezaLegal != NaturezaLegal
        || campos.ComposicaoVagas != ComposicaoVagas
        || !string.Equals(campos.ComposicaoOrigem, ComposicaoOrigem, StringComparison.Ordinal)
        || campos.RegraRemanejamento != RegraRemanejamento
        || campos.RemanejamentoParametros != RemanejamentoParametros
        || !campos.RegraDeAplicabilidade!.MesmoConteudo(RegraDeAplicabilidade)
        || campos.AcaoQuandoIndeferido != AcaoQuandoIndeferido;

    private void AplicarCampos(CamposResolvidosDaModalidade campos)
    {
        Nome = campos.Nome!;
        Descricao = campos.Descricao;
        NaturezaLegal = campos.NaturezaLegal;
        ComposicaoVagas = campos.ComposicaoVagas;
        ComposicaoOrigem = campos.ComposicaoOrigem;
        RegraRemanejamento = campos.RegraRemanejamento;
        RemanejamentoParametros = campos.RemanejamentoParametros;
        RegraDeAplicabilidade = campos.RegraDeAplicabilidade!;
        AcaoQuandoIndeferido = campos.AcaoQuandoIndeferido;
        BaseLegal = campos.BaseLegal;
    }

}
