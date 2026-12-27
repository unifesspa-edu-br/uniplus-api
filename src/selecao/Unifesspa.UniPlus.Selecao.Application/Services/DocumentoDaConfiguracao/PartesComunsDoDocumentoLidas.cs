namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static LeituraDoJsonDoDocumento;

/// <summary>
/// As partes do documento que a fase e a etapa escrevem do mesmo jeito: a banca, a regra de deliberação, os parâmetros do
/// recurso, o procedimento de recurso e o alvo dele. Copia como foi escrito; quem confere é o domínio.
/// </summary>
internal static class PartesComunsDoDocumentoLidas
{
    internal static BancaNoDocumento Banca(int posicao, JsonObject banca) => LerDeclaracoesDoRecurso(new(
        posicao,
        Texto(banca, "chave")!,
        Texto(banca, "tipoBancaCodigo")!,
        Textos(banca, "categoriasDocumentoCodigos"),
        Deliberacao(Objeto(banca, "regraDeDeliberacao")),
        Texto(banca, "consequenciaDaAusencia"),
        Valor<decimal>(banca, "limiteDeCadastrosPorAvaliador"),
        Texto(banca, "formaDeAtribuicaoAosAvaliadores"),
        banca["modalidadesDaConvocacao"] is JsonArray ? Textos(banca, "modalidadesDaConvocacao") : null,
        banca["itensDeConferencia"] is JsonArray ? [.. Itens(banca, "itensDeConferencia").Select(static item => ItemDeConferencia(item.Item))] : null,
        DeclaracoesDaBancaLidas.Sessao(banca),
        DeclaracoesDaBancaLidas.Liberacao(banca)), banca);

    private static BancaNoDocumento LerDeclaracoesDoRecurso(BancaNoDocumento declaracao, JsonObject banca) => declaracao with
    {
        ImpedeQuemAvaliouDeJulgarORecurso = Valor<bool>(banca, "impedeQuemAvaliouDeJulgarORecurso"),
        CriterioDeAtribuicaoDoRecurso = Texto(banca, "criterioDeAtribuicaoDoRecurso"),
        PresidenciaPodeRedesignarAnalise = Valor<bool>(banca, "presidenciaPodeRedesignarAnalise"),
        PresidenciaPodeRedesignarRecurso = Valor<bool>(banca, "presidenciaPodeRedesignarRecurso"),
        BancaQueJulgaORecurso = Texto(banca, "bancaQueJulgaORecurso"),
    };

    private static ItemDeConferenciaDeclarado ItemDeConferencia(JsonObject item) => new(
        Texto(item, "chave"), Texto(item, "texto"), ExigenciasDoDocumentoLidas.CondicoesOuNulas(item["condicoes"]));

    internal static DeclaracaoDaDeliberacao? Deliberacao(JsonObject? bloco) => bloco is null
        ? null
        : new(
            Texto(bloco, "modo"),
            Valor<int>(bloco, "integrantes"),
            Valor<int>(bloco, "suplentes") ?? 0,
            new(Valor<int>(bloco, "quorum"),
            Texto(bloco, "criterio"),
            Texto(bloco, "desempate"),
            Texto(bloco, "encerramento"),
            Texto(bloco, "semUnanimidade")),
            Faixa(Objeto(bloco, "faixaDeIntegrantes")),
            Valor<bool>(bloco, "temVicePresidente"));

    private static FaixaDeIntegrantes? Faixa(JsonObject? faixa) => faixa is null
        ? null
        : new(Valor<int>(faixa, "minimo") ?? 0, Valor<int>(faixa, "maximo") ?? 0);

    // Os códigos seguem como texto até o domínio, que recusa o desconhecido junto das demais causas; o esquema já fecha as opções.
    internal static ParametrosDeclaradosDoRecurso ParametrosDoRecurso(JsonObject regra) => new(
        new PrazoDeclarado(Valor<decimal>(regra, "prazoValor"), Texto(regra, "prazoUnidade")),
        Valor<bool>(regra, "admiteInstanciaSuperior") ?? false,
        new PrazoDeclarado(Valor<decimal>(regra, "prazoSegundaInstanciaValor"), Texto(regra, "prazoSegundaInstanciaUnidade")),
        Texto(regra, "efeitoSuspensivo"),
        Texto(regra, "quemPodeRecorrer"),
        Texto(regra, "guardaDaVaga"),
        Texto(regra, "formularioCodigo"))
    {
        FormaDeAberturaDoRecurso = Texto(regra, "formaDeAberturaDoRecurso"),
    };

    internal static ProcedimentoNoDocumento Procedimento(int posicao, JsonObject procedimento) => new(
        posicao,
        CodigoDoCatalogo<TipoMotivoDeDecisao>(Texto(procedimento, "tipoDeDecisao")),
        Alvo(Objeto(procedimento, "alvo")),
        ReferenciaOuVazia(procedimento, "regra"));

    internal static AlvoNoDocumento? Alvo(JsonObject? alvo) =>
        alvo is null ? null : new(Texto(alvo, "itemDeAvaliacaoChave"), Texto(alvo, "areaDoEnem"));

    internal static ProdutoNoDocumento Produto(int posicao, JsonObject produto) => new(
        posicao,
        Texto(produto, "atoCodigo")!,
        CodigoDoCatalogo<PapelDaPublicacaoPrevista>(Texto(produto, "papel")),
        Texto(produto, "bancaResponsavelChave"),
        Textos(produto, "bancasQuePublicamChaves") is { Length: > 0 } chaves ? chaves : null);

    internal static string?[]? TiposDeDecisao(JsonObject pai) =>
        pai["tiposDeDecisao"] is JsonArray lista ? [.. lista.Select(static tipo => tipo?.GetValue<string>())] : null;

    internal static RegraDeRecursoNoDocumento RegraDeRecurso(JsonObject regra) => new(
        new(Texto(regra, "regraCodigo"), Texto(regra, "regraVersao")),
        Texto(regra, "publicacaoDeReferenciaAtoCodigo"),
        ParametrosDoRecurso(regra),
        [.. Itens(regra, "procedimentosDeRecurso").Select(static item => Procedimento(item.Posicao, item.Item))]);
}
