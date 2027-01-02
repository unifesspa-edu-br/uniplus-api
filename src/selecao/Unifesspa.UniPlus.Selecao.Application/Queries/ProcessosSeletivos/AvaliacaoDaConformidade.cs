namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.MotivosDeDecisao;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Domain.ProcessosSeletivos.Retificacao;
using Domain.ValueObjects;

using DTOs;

using Microsoft.Extensions.Options;

using Services;
using Services.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;

/// <summary>
/// Avalia o checklist de conformidade de um processo seletivo: lê o que o agregado não tem e projeta o
/// resultado de <see cref="ChecklistDeConformidade"/> para o DTO público. O checklist em si vive no Domain,
/// coincide com a conferência da configuração que <c>Publicar</c> e <c>Retificar</c> aplicam: a fonte
/// única evita que a leitura pública e a publicação divirjam.
/// </summary>
/// <remarks>
/// <para>
/// <b>O contexto que o agregado não tem.</b> O calendário vigente é do módulo Configuração, e o reconhecimento do
/// fuso institucional depende da base de fusos do runtime. As duas leituras são resolvidas aqui e passadas
/// prontas, porque o Domain não lê reader nem serviço (ADR-0042). Sem elas, o checklist teria de inferir o que
/// não sabe, e devolveria conforme para processo que a publicação recusa.
/// </para>
/// <para>
/// <b>Corretores.</b> O mínimo de integrantes das bancas depende do número de corretores que a regra de consolidação de
/// cada etapa exige. O painel o lê pelo mesmo serviço que o congelamento usa e mostra a pendência que a publicação
/// recusaria.
/// </para>
/// <para>
/// <b>Avisos.</b> Os avisos vêm de <c>ChecklistDeConformidade.AvaliarAvisos</c> e viajam em lista própria: só a
/// consulta de conformidade os calcula, nunca a conferência que congela a versão.
/// </para>
/// </remarks>
public sealed class AvaliacaoDaConformidade(
    LeituraDaVersaoPublicadaDoPainel versaoPublicada,
    LeituraDosCadastrosDoPainel cadastros,
    IMotivoDeDecisaoDoProcessoRepository motivos,
    ConferenciaDoCatalogoEDaProtecao catalogos,
    IOptions<ProvaPresencialOptions> options,
    RecopiaAoCongelar recopia,
    TimeProvider relogio)
{
    /// <summary>
    /// Item do checklist para a versão publicada que o codec não lê: sem ela não há classificação
    /// congelada para conferir, e a retificação recusaria o processo pelo mesmo motivo.
    /// </summary>
    internal const string CodigoDoItemDosGatilhos = "exigencia_condicao_cita_dado_conhecido";

    internal const string CodigoDaVersaoPublicadaIlegivel = "cronograma_versao_publicada_legivel";

    /// <summary>O painel do processo gravado: a declaração, a versão publicada e os motivos escolhidos são os que estão gravados.</summary>
    internal async Task<ConformidadeProcessoSeletivoDto> AvaliarAsync(ProcessoSeletivo processo, CancellationToken cancellationToken)
    {
        VersaoPublicadaNoPainel publicada = await versaoPublicada.LerAsync(processo.Id, cancellationToken).ConfigureAwait(false);
        MotivosEscolhidos escolhidos = new(
            await motivos.ListarEscolhaAtualComOrigemAsync(processo.Id, cancellationToken).ConfigureAwait(false), publicada.NumeroDaVersaoQueNasce);
        LeiturasDoPainel leituras = await cadastros.LerAsync(processo, publicada, escolhidos, cancellationToken).ConfigureAwait(false);
        CatalogoVivo catalogo = await catalogos.LerAsync(processo, cancellationToken).ConfigureAwait(false);

        DeclaracoesMantidasAusentes ausentes = await versaoPublicada.LerAusenciasAsync(processo.Id, publicada, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return Projetar(processo, processo.Declaracao(), leituras, catalogo, publicada, ItensDaAprovacao(processo, catalogo), ausentes);
    }

    /// <summary>
    /// O painel do processo que ainda não foi publicado, calculado sobre o documento do rascunho e na ordem da publicação: a aprovação da
    /// proteção, depois a recópia que o congelamento faz da coleta, das unidades e da proteção, e então o checklist sobre a declaração já
    /// recopiada, com a posição enviada e as partes que a leitura recusou. A recusa da recópia aparece como itens pendentes e o checklist
    /// segue sobre a declaração sem a recópia. Não grava nada: o processo nasce em memória em <c>ConfiguracaoDoRascunhoAPublicar</c> e nunca
    /// entra no contexto do banco, e a recópia não gera evento (só a emissão da versão gera). Os motivos escolhidos são os do documento;
    /// quando há versão vigente, suas declarações ausentes protegidas também aparecem no checklist.
    /// </summary>
    internal async Task<ConformidadeProcessoSeletivoDto> AvaliarAntesDaPrimeiraPublicacaoAsync(
        ProcessoSeletivo processo, PrimeiraPublicacaoDoRascunho origem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(origem);

        MotivosEscolhidos escolhidos = await origem.EscolhaDeMotivosAsync(motivos, processo.Id, cancellationToken).ConfigureAwait(false);
        LeiturasDoPainel leituras = await cadastros.LerAsync(processo, VersaoPublicadaNoPainel.Nenhuma, escolhidos, cancellationToken).ConfigureAwait(false);
        CatalogoVivo catalogo = await catalogos.LerAsync(processo, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ItemConformidadeDto> daAprovacao = ItensDaAprovacao(processo, catalogo);
        Result<RecopiadoAoCongelar> recopiado = await recopia
            .RecopiarAsync(processo, catalogo, origem, leituras.MunicipiosDoGeo, cancellationToken).ConfigureAwait(false);
        ConfiguracaoDeclarada declaracao = origem.DeclaracaoConferida(processo);

        VersaoPublicadaNoPainel publicada = await versaoPublicada.LerAsync(processo.Id, cancellationToken).ConfigureAwait(false);
        DeclaracoesMantidasAusentes ausentes = await versaoPublicada.LerAusenciasAsync(processo.Id, publicada, origem.Instante.Instante, cancellationToken).ConfigureAwait(false);
        return Projetar(processo, declaracao, leituras, catalogo, VersaoPublicadaNoPainel.Nenhuma, [.. daAprovacao, .. ItensDaRecopia(recopiado, declaracao, origem), .. ItensDoMomentoRecusado(declaracao, origem, ausentes)], ausentes);
    }

    private static IEnumerable<ItemConformidadeDto> ItensDoMomentoRecusado(
        ConfiguracaoDeclarada declaracao, PrimeiraPublicacaoDoRascunho origem, DeclaracoesMantidasAusentes ausentes) =>
        declaracao.Vagas.Preenchimento is not null || origem.MomentoEnviado is null ? [] :
        ConfiguracaoAptaACongelar.CausasIndependentesDaLeitura(declaracao, ausentes, origem.MomentoEnviado)
            .Where(static causa => causa.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria)
            .Select(static causa => new ItemConformidadeDto($"{causa.Error.Code}:{causa.Field}", DimensaoConformidade.PreenchimentoDasVagas, causa.Error.Message, false));

    private ConformidadeProcessoSeletivoDto Projetar(
        ProcessoSeletivo processo, ConfiguracaoDeclarada declaracao, LeiturasDoPainel leituras, CatalogoVivo catalogo, VersaoPublicadaNoPainel publicada,
        IReadOnlyList<ItemConformidadeDto> antesDoChecklist, DeclaracoesMantidasAusentes ausentes)
    {
        ItemConformidadeDto[] itens =
        [
            .. antesDoChecklist,
            .. ItensDoChecklist(processo, declaracao, leituras, catalogo, publicada, ausentes),
            .. ItemDaVersaoIlegivel(publicada.Falha ?? publicada.Historico.Falha),
        ];
        AvisoConformidadeDto[] avisos = [.. ChecklistDeConformidade.AvaliarAvisos(declaracao, leituras.TiposDeAtoUnicos.Nomes, catalogo.DadosDeModalidade)
            .Select(static aviso => new AvisoConformidadeDto(aviso.Codigo, aviso.Dimensao, aviso.Mensagem))];

        return new ConformidadeProcessoSeletivoDto(processo.Id, itens, avisos);
    }

    // A aprovação da proteção se avalia antes da recópia, como a publicação faz.
    private static ItemConformidadeDto[] ItensDaAprovacao(ProcessoSeletivo processo, CatalogoVivo catalogo) =>
    [
        .. ConferenciaDaAprovacaoDaProtecao.PendenciasDosTiposDeDocumento(processo, catalogo.TiposVivos)
            .Select(static erro => ItemDaProtecaoPendente(erro, DimensaoConformidade.ExigenciasDocumentais)),
        .. ConferenciaDaAprovacaoDaProtecao.PendenciasDosDados(processo, catalogo.Dados)
            .Select(static erro => ItemDaProtecaoPendente(erro, DimensaoConformidade.ColetaDeDados)),
    ];

    // Cada recusa da recópia é um item pendente com o código e o ponteiro, como o de cada parte que a leitura recusou.
    private static IEnumerable<ItemConformidadeDto> ItensDaRecopia(Result<RecopiadoAoCongelar> recopiado, ConfiguracaoDeclarada declaracao, PrimeiraPublicacaoDoRascunho origem) =>
        recopiado.IsSuccess
            ? []
            : ConferenciaDaConfiguracaoAoCongelar.NoDocumento(recopiado.Errors, declaracao, origem).Select(static causa => new ItemConformidadeDto(
                $"{causa.Error.Code}:{causa.Field}", causa.Field is null ? DimensaoConformidade.ColetaDeDados : DimensaoConformidade.DoBlocoDoDocumento(causa.Field),
                causa.Error.Message, Ok: false));

    // A mesma proteção e a mesma aprovação que a publicação e a retificação avaliam, sobre a mesma leitura dos tipos de
    // documento: o painel não aprova o que elas recusam.
    private IEnumerable<ItemConformidadeDto> ItensDoChecklist(
        ProcessoSeletivo processo, ConfiguracaoDeclarada declaracao, LeiturasDoPainel leituras, CatalogoVivo catalogo, VersaoPublicadaNoPainel publicada, DeclaracoesMantidasAusentes ausentes)
    {
        CadastrosDaConfiguracao conferidos = CadastrosConferidos(processo, leituras, catalogo, publicada, ausentes);

        return ChecklistDeConformidade
            .AvaliarConformidade(declaracao, conferidos)
            .Select(static item => new ItemConformidadeDto(item.Codigo, item.Dimensao, item.Mensagem, item.Ok))
            .Append(ItemDosGatilhos(declaracao, catalogo, conferidos));
    }

    // Fica na aplicação porque a conferência pede o catálogo vivo inteiro, que o checklist do domínio não recebe.
    private static ItemConformidadeDto ItemDosGatilhos(ConfiguracaoDeclarada declaracao, CatalogoVivo catalogo, CadastrosDaConfiguracao conferidos) =>
        new(
            CodigoDoItemDosGatilhos,
            DimensaoConformidade.ExigenciasDocumentais,
            "Exigência documental: a condição de aplicação cita só dados conhecidos no formulário que entrega a exigência",
            Ok: ConferenciaDosDadosDosGatilhos.Conferir(declaracao, catalogo.PorCodigo, conferidos, new HashSet<string>(StringComparer.Ordinal)).Count == 0
                && !ConferenciaDosDadosDosGatilhos.AlgumaCitaDadoNaoLido(declaracao, conferidos));

    private CadastrosDaConfiguracao CadastrosConferidos(
        ProcessoSeletivo processo, LeiturasDoPainel leituras, CatalogoVivo catalogo, VersaoPublicadaNoPainel publicada, DeclaracoesMantidasAusentes ausentes)
    {
        return new(leituras.Contexto, catalogo.DadosDeModalidade, leituras.TiposDeAtoUnicos, leituras.Regras.Corretores,
            Protecao(processo, catalogo, publicada), leituras.MotivosEscolhidos, publicada.Historico)
        {
            Regras = leituras.Regras.Regras,
            NomesDasFases = catalogo.NomesDasFases,
            MunicipiosDoGeo = leituras.MunicipiosDoGeo,
            LimiteDeMunicipiosDeProva = options.Value.LimiteDeMunicipios,
            Precedencias = leituras.Precedencias,
            Assinantes = leituras.Assinantes,
            CatalogoDosDados = CatalogoDosDadosCitadosDoVivo.De(catalogo.Dados),
            DadosParaOpcoes = CatalogoDosDadosCitadosDoVivo.ParaOpcoes(catalogo.Dados),
            DadosDoCandidato = CatalogoDosDadosCitadosDoVivo.DadosDoCandidato(catalogo.Dados),
            DeclaracoesMantidasAusentes = ausentes,
        };
    }

    private static ProtecaoVigenteDasExigencias Protecao(ProcessoSeletivo processo, CatalogoVivo catalogo, VersaoPublicadaNoPainel publicada) =>
        ProtecaoVigenteDasExigenciasDoProcesso.Montar(processo, catalogo.TiposVivos, catalogo.Dados, publicada.CongeladoNaVersao).Exigencias;

    // O código do item é único no checklist: leva o alvo (o tipo ou o dado, em Origem), porque vários itens pendentes dividem a
    // mesma invariante.
    private static ItemConformidadeDto ItemDaProtecaoPendente(FieldError erro, string dimensao) =>
        new($"{erro.Error.Code}:{erro.Origem}", dimensao, erro.Error.Message, Ok: false);

    private static IEnumerable<ItemConformidadeDto> ItemDaVersaoIlegivel(DomainError? falha) =>
        falha is null
            ? []
            : [new ItemConformidadeDto(CodigoDaVersaoPublicadaIlegivel, DimensaoConformidade.Cronograma, falha.Message, Ok: false)];
}
