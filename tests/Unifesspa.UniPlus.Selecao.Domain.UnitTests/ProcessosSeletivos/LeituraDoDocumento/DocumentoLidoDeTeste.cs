namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O documento e os cadastros citados que os testes da leitura montam: o que não declaram tem o valor de um documento completo e conforme.</summary>
internal static class DocumentoLidoDeTeste
{
    internal const string CodigoDaConvencao = "CONTAGEM-DE-TESTE";
    internal const string CodigoDoProcedimento = "PROCEDIMENTO_RECURSO_RECALCULO";
    internal const string AtoDoResultado = "RESULTADO_PRELIMINAR";
    internal const string AtoDoDefinitivo = "RESULTADO_DEFINITIVO";

    private const string Hash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    internal static readonly DateTimeOffset LidoEm = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);

    internal static CadastrosCitadosNoDocumento Cadastros(params string[] codigosDeModalidade) => new(LidoEm)
    {
        VagasEExigencias = new() { Modalidades = ModalidadesDoCadastro(["AC", .. codigosDeModalidade.Where(static codigo => codigo != "AC")]) },
        Unidades = Unidades(),
        TiposDeProcesso = new Dictionary<string, TipoProcessoSnapshot> { ["SISU"] = TiposDeProcessoDeTeste.Sisu },
        TiposFase = TiposFase(),
        TiposDeBanca = new Dictionary<string, TipoDeBancaCopiado> { ["ANALISE_RECURSOS"] = TiposDeBancaCopiadosDeTeste.DeRecursos() },
        CategoriasDeDocumento = new Dictionary<string, CategoriaDeDocumentoCitada> { ["IDENTIDADE"] = new(Guid.CreateVersion7(), "IDENTIDADE", "Identidade") },
        Localidades = new Dictionary<string, LocalidadeRegente> { ["1504208"] = LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value! },
        Catalogo = new()
        {
            Regras = Regras(),
            TiposDeAto = new HashSet<string>(StringComparer.Ordinal) { AtoDoResultado, AtoDoDefinitivo },
        },
    };

    private static Dictionary<string, ModalidadeNoCadastro> ModalidadesDoCadastro(string[] codigos) =>
        codigos.ToDictionary(static codigo => codigo,
            static codigo => ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas));

    private static Dictionary<string, UnidadeCitada> Unidades() => new()
    {
        ["CEPS"] = Unidade(UnidadesDeTeste.Ceps, "ceps"),
        ["CGA"] = Unidade(UnidadesDeTeste.Cga, "cga"),
    };

    private static UnidadeCitada Unidade(UnidadeResponsavelSnapshot modelo, string identificadorNoEnderecoWeb) =>
        new(modelo.OrigemId, UnidadeAdministradoraSnapshot.Criar(modelo.Sigla, modelo.Sigla, identificadorNoEnderecoWeb, modelo.Nome, "ADMINISTRATIVA").Value!);

    private static Dictionary<string, OrigemDoTipoDeFase> TiposFase() => new()
    {
        ["INSCRICAO"] = TipoFase("INSCRICAO"),
        ["RECURSO"] = TipoFase("RECURSO"),
        ["RESULTADO"] = TipoFase("RESULTADO"),
    };

    private static Dictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> Regras() => new()
    {
        [(CodigoDaConvencao, "v1")] = Regra(TipoRegra.ConvencaoContagemPrazo, CodigoDaConvencao),
        [(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1")] = Regra(TipoRegra.RegraPrazoRecurso, RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo()),
        [(CodigoDoProcedimento, "v1")] = Regra(TipoRegra.RegraProcedimentoRecurso, CodigoDoProcedimento),
    };

    internal static DeclaracoesDoDocumento Documento(params FaseNoDocumento[] fases) => new(Identificacao(), fases);

    internal static IdentificacaoNoDocumento Identificacao() =>
        new("Processo Seletivo de Exemplo 2027", "SISU", "CEPS", OrigemCandidatos.ImportacaoExterna, "1504208", IdentificadoresDeTeste.NovoValor(), new(CodigoDaConvencao, "v1"));

    internal static FaseNoDocumento Fase(int posicao, string chave, string tipoFase = "INSCRICAO", string? unidade = "CEPS") =>
        new(posicao, chave, new(tipoFase, unidade), new(null, null), new([], null, null), [], null);

    internal static FaseNoDocumento Publicando(this FaseNoDocumento fase, params ProdutoNoDocumento[] produtos) =>
        fase with { Publicacoes = fase.Publicacoes with { Produtos = produtos } };

    internal static BancaNoDocumento Banca(int posicao, string chave, string tipo, string[] categorias, DeclaracaoDaDeliberacao? regra = null) =>
        new(posicao, chave, tipo, categorias, regra, ModalidadesDaConvocacao: ["AC"]);

    internal static BancaNoDocumento SemModalidades(this BancaNoDocumento banca) => banca with { ModalidadesDaConvocacao = null };

    internal static CondicaoNoDocumento Condicao(TipoDeCondicaoDeHomologacao? tipo, int edicao, string motivo) => new(tipo, edicao, motivo, null);

    internal static ProdutoNoDocumento Preliminar(int posicao, string ato) => new(posicao, ato, PapelDaPublicacaoPrevista.Preliminar);

    internal static ProdutoNoDocumento Definitivo(int posicao, string ato) => new(posicao, ato, PapelDaPublicacaoPrevista.Definitivo);

    internal static IdentificacaoECronogramaLidos Ler(DeclaracoesDoDocumento documento) =>
        IdentificacaoECronogramaLidos.Ler(documento, Cadastros());

    internal static IdentificacaoECronogramaLidos Ler(IdentificacaoNoDocumento identificacao, params FaseNoDocumento[] fases) =>
        IdentificacaoECronogramaLidos.Ler(new(identificacao, fases), Cadastros());

    internal static CronogramaDoProcesso Cronograma(IdentificacaoECronogramaLidos lidos) =>
        CronogramaDoProcesso.Do(lidos.Cronograma.CronogramaFases, lidos.Origem);

    internal static ConfiguracaoDeclarada Configuracao(IdentificacaoECronogramaLidos lidos)
    {
        ConfiguracaoDeclarada raiz = ProcessoConformeFactory.Criar().Declaracao();

        return new ConfiguracaoDeclarada(
            lidos.Identidade, lidos.Cronograma, raiz.Avaliacao, raiz.Vagas, raiz.Exigencias, raiz.Coleta, raiz.DivulgacaoETaxa)
        {
            Origem = lidos.Origem,
        };
    }

    internal static (string? Ponteiro, string Codigo)[] PartesRecusadas(IdentificacaoECronogramaLidos lidos) =>
        [.. lidos.Origem.PartesRecusadas.Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code))];

    internal static string[] Mensagens(IdentificacaoECronogramaLidos lidos) =>
        [.. lidos.Origem.PartesRecusadas.Select(static parte => parte.Causa.Error.Message)];

    private static OrigemDoTipoDeFase TipoFase(string codigo) =>
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false);

    private static RegraDoCatalogoCitada Regra(TipoRegra tipo, string codigo) => new(tipo, ReferenciaRegra.De(codigo, "v1", Hash), default);
}
