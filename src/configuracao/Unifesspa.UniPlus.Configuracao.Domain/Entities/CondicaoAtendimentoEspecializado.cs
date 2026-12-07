namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Condição que habilita atendimento especializado — cadastro institucional
/// (UNI-REQ-0012, módulo Configuração): diz <i>qual é a condição</i> que ampara
/// um pedido de atendimento especializado (ex.: PCD, dislexia, lactante), nunca o
/// recurso concedido nem a solicitação de um candidato (essas vivem no Módulo
/// Seleção). Dado institucional sem PII (LGPD inaplicável).
/// </summary>
/// <remarks>
/// <para>O <see cref="Codigo"/> (value object <see cref="CodigoCondicao"/>) é a
/// chave natural, único entre condições vivas (índice único parcial
/// <c>WHERE is_deleted = false</c>) — e <b>editável</b>, pois o consumo
/// cross-módulo é por snapshot-copy desacoplado (ADR-0061): editar o código vivo
/// não altera o rótulo já congelado numa solicitação de Seleção. A unicidade é
/// checada pelo handler (com proteção de corrida via índice).</para>
/// <para>O código reservado <see cref="CodigoCondicao.Pcd"/> não pode ser
/// renomeado (este agregado bloqueia em <see cref="Atualizar"/>) nem removido (o
/// handler de remoção bloqueia) — a ADR-0067 o referencia literalmente.</para>
/// <para>A remoção é lógica e é recusada quando um processo seletivo não excluído
/// cita a condição.</para>
/// </remarks>
public sealed class CondicaoAtendimentoEspecializado : SoftDeletableEntity, IAuditableEntity
{
    private static readonly CampoTextual CampoNome = CamposDoCadastroDeAtendimento.Nome(
        "Nome da condição", TamanhosMaximosDoAtendimento.NomeDaCondicao, CondicaoAtendimentoErrorCodes.NomeTamanho);
    private static readonly CampoTextual CampoDescricao = CamposDoCadastroDeAtendimento.Descricao(
        "Descrição da condição", CondicaoAtendimentoErrorCodes.DescricaoTamanho);

    public CodigoCondicao Codigo { get; private set; } = null!;
    public string Nome { get; private set; } = string.Empty;
    public string? Descricao { get; private set; }

    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    // EF Core materialization
    private CondicaoAtendimentoEspecializado()
    {
    }

    /// <summary>
    /// Valida e normaliza código, nome e descrição (os três campos editáveis),
    /// acumulando toda violação independente em vez de parar na primeira — sem
    /// mutar nada. Existe para o handler validar o payload por inteiro antes de
    /// qualquer I/O (checagem de unicidade do código, leitura por Id).
    /// </summary>
    public static Result<(CodigoCondicao Codigo, string Nome, string? Descricao)> ValidarCamposEditaveis(
        string? codigo, string? nome, string? descricao)
    {
        List<FieldError> erros = [];
        Result<CodigoCondicao> codigoResult = CodigoCondicao.Criar(codigo);
        if (codigoResult.IsFailure)
        {
            erros.Add(new("codigo", codigoResult.Error!));
        }

        string? nomeNormalizado = CampoNome.Obrigatorio(nome, "nome", CondicaoAtendimentoErrorCodes.NomeObrigatorio, erros);
        string? descricaoNormalizada = CampoDescricao.Opcional(descricao, "descricao", erros);
        return erros.Count > 0
            ? Result<(CodigoCondicao, string, string?)>.ValidationFailure(erros)
            : Result<(CodigoCondicao, string, string?)>.Success((codigoResult.Value!, nomeNormalizado!, descricaoNormalizada));
    }

    /// <summary>
    /// Cria uma nova condição de atendimento especializado. Revalida código, nome
    /// e descrição, acumulando toda violação na mesma resposta. A unicidade do código
    /// entre condições vivas é responsabilidade do handler.
    /// </summary>
    public static Result<CondicaoAtendimentoEspecializado> Criar(string? codigo, string? nome, string? descricao)
    {
        Result<(CodigoCondicao Codigo, string Nome, string? Descricao)> campos =
            ValidarCamposEditaveis(codigo, nome, descricao);
        if (campos.IsFailure)
        {
            return Result<CondicaoAtendimentoEspecializado>.ValidationFailure(campos.Errors);
        }

        var condicao = new CondicaoAtendimentoEspecializado();
        condicao.AplicarCampos(campos.Value.Codigo, campos.Value.Nome, campos.Value.Descricao);

        return Result<CondicaoAtendimentoEspecializado>.Success(condicao);
    }

    /// <summary>
    /// Verifica se a transição do código atual para <paramref name="novoCodigo"/>
    /// é permitida — recusa apenas quando o código atual é o reservado
    /// <see cref="CodigoCondicao.Pcd"/> e o novo não é (ADR-0067). Não muta o
    /// agregado; existe para o handler avaliar essa regra logo após o fetch,
    /// antes da consulta de unicidade (que não faz sentido rodar se a transição
    /// já é proibida) — a mesma checagem é revalidada dentro de
    /// <see cref="Atualizar"/> como rede de segurança.
    /// </summary>
    public Result ValidarTransicaoDeCodigo(CodigoCondicao novoCodigo)
    {
        ArgumentNullException.ThrowIfNull(novoCodigo);

        if (Codigo.EhProtegido && !novoCodigo.EhProtegido)
        {
            return Result.Failure(new DomainError(
                CondicaoAtendimentoErrorCodes.CodigoProtegidoNaoEditavel,
                $"A condição reservada '{CodigoCondicao.Pcd}' não pode ter o código alterado."));
        }

        return Result.Success();
    }

    /// <summary>
    /// Atualiza os atributos da condição. O <c>Codigo</c> é editável e sua
    /// unicidade (quando alterado) é responsabilidade do handler — <b>exceto</b>
    /// quando o código atual é <see cref="CodigoCondicao.Pcd"/>: a condição
    /// reservada não pode ser renomeada (<see cref="ValidarTransicaoDeCodigo"/>).
    /// Revalida código, nome e descrição, acumulando toda violação na mesma resposta.
    /// </summary>
    public Result Atualizar(string? codigo, string? nome, string? descricao)
    {
        Result<(CodigoCondicao Codigo, string Nome, string? Descricao)> campos =
            ValidarCamposEditaveis(codigo, nome, descricao);
        if (campos.IsFailure)
        {
            return Result.ValidationFailure(campos.Errors);
        }

        Result transicao = ValidarTransicaoDeCodigo(campos.Value.Codigo);
        if (transicao.IsSuccess)
        {
            AplicarCampos(campos.Value.Codigo, campos.Value.Nome, campos.Value.Descricao);
        }

        return transicao;
    }

    private void AplicarCampos(CodigoCondicao codigo, string nome, string? descricao)
    {
        Codigo = codigo;
        Nome = nome;
        Descricao = descricao;
    }
}
