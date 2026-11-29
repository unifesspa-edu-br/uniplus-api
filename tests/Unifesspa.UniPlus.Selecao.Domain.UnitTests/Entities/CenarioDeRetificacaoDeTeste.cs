namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O cenário das retificações que conferem os dados coletados nas versões publicadas: a inscrição coleta
/// <c>TEM_RENDA</c> e o grupo <c>FAMILIA</c> nas duas versões publicadas, e <see cref="Novo"/> só na segunda, que é a base da
/// retificação; a habilitação, quando existe, coleta <c>COMPROVANTE</c> nas duas.
/// </summary>
internal static class CenarioDeRetificacaoDeTeste
{
    /// <summary>Coletado pela inscrição só na versão base.</summary>
    internal const string Novo = "NOVO";

    internal sealed record Cenario(
        ProcessoSeletivo Processo, FaseCronograma Inscricao, FaseCronograma Habilitacao, FaseCronograma Matricula, FatosDasVersoesPublicadas Publicadas)
    {
        public CadastrosDaConfiguracao Cadastros => CadastrosDeTeste.Com(fatosDasVersoesPublicadas: Publicadas);

        public DomainError? PrimeiraCausa() => CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(Processo, Cadastros);
    }


    internal static Cenario Publicado(bool comHabilitacao = true)
    {
        FaseCronograma inscricao = Fase(1, "INSCRICAO", coletaInscricao: true);
        FaseCronograma habilitacao = Fase(2, "HABILITACAO");
        FaseCronograma matricula = Fase(3, "MATRICULA");
        ProcessoSeletivo processo = ProcessoComFases(inscricao, habilitacao, matricula);
        processo.DefinirItens([Item("TEM_RENDA", 0)], grupos: [Familia(2, "MEMBRO_RENDA")]).IsSuccess.Should().BeTrue();
        if (comHabilitacao)
        {
            DefinirHabilitacao(processo, habilitacao);
        }

        ConfiguracaoPublicada primeira = VersoesPublicadasDeTeste.DoProcesso(processo);
        processo.DefinirItens([Item("TEM_RENDA", 0), Item(Novo, 1)]).IsSuccess.Should().BeTrue();
        FatosDasVersoesPublicadas publicadas = VersoesPublicadasDeTeste.SemEixosCongelados([primeira, VersoesPublicadasDeTeste.DoProcesso(processo)]);
        return new Cenario(processo, inscricao, habilitacao, matricula, publicadas);
    }

    internal static ProcessoSeletivo ProcessoComFases(FaseCronograma inscricao, FaseCronograma habilitacao, FaseCronograma matricula)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: inscricao);
        Result cronograma = processo.DefinirCronogramaFases([inscricao, habilitacao, matricula], []);
        cronograma.IsSuccess.Should().BeTrue(cronograma.Error?.Message);
        return processo;
    }

    internal static void DefinirHabilitacao(ProcessoSeletivo processo, FaseCronograma habilitacao)
    {
        processo.DefinirFormulario(
                PapelDoFormularioDeTeste.Habilitacao, habilitacao.Id, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao))
            .IsSuccess.Should().BeTrue();
        processo.DefinirFatosColetados(PapelDoFormularioDeTeste.Habilitacao, [Item("COMPROVANTE", 0)]).IsSuccess.Should().BeTrue();
    }

    internal static FaseCronograma Fase(int ordem, string codigo, bool coletaInscricao = false, bool coletaIsencao = false) =>
        FaseCronograma.Criar(Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(
                Guid.CreateVersion7(), codigo, OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: coletaInscricao, coletaSolicitacaoIsencao: coletaIsencao),
            new DecisoesDeCronogramaDaFase(
                ordem, Inicio: new DateTimeOffset(2026, 1, ordem, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, ordem + 1, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar(codigo, PapelDaPublicacaoPrevista.Definitivo)], EmiteParecerIndividual: false, RegraRecurso: null),
            bancasRequeridas: []).Value!;

    internal static FatoColetado Item(string codigo, int ordem) =>
        FatoColetadoDeTeste.Coletando(codigo, ordem).ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir();

    internal static FatoColetado Campo(string codigo, int ordem) =>
        FatoColetadoDeTeste.Coletando(codigo, ordem).ComObrigatoriedade(Obrigatoriedade.Sempre).Construir();

    internal static FatoColetado ItemQueCita(string codigo, int ordem, string citado) =>
        FatoColetadoDeTeste.Coletando(codigo, ordem)
            .ExibidoQuando(ExibicaoDeTeste.Quando(citado, Operador.Igual, true))
            .NaSecao(FormularioDeTeste.Secao)
            .Construir();

    internal static GrupoColetado Familia(int ordem, params string[] campos) =>
        GrupoColetadoDeTeste.Agrupando("FAMILIA", ordem)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos([.. campos.Select(static (campo, indice) => Campo(campo, indice))])
            .Construir();

    internal static PredicadoDnf Cita(string fato) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(fato, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;

    internal static FatosDasVersoesPublicadas PublicarFormulariosNaMesmaFase(ProcessoSeletivo processo, FaseCronograma unica)
    {
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirFormulario(
                PapelDoFormularioDeTeste.IsencaoTaxa, unica.Id, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa))
            .IsSuccess.Should().BeTrue();
        processo.DefinirFatosColetados(PapelDoFormularioDeTeste.IsencaoTaxa, [Item("COMPROVANTE", 0)]).IsSuccess.Should().BeTrue();
        ConfiguracaoPublicada primeira = VersoesPublicadasDeTeste.DoProcesso(processo);
        processo.DefinirItens([Item("TEM_RENDA", 0), Item(Novo, 1)]).IsSuccess.Should().BeTrue();
        processo.DefinirFatosColetados(PapelDoFormularioDeTeste.IsencaoTaxa, [Item("COMPROVANTE", 0), Item("LAUDO", 1)])
            .IsSuccess.Should().BeTrue();
        return VersoesPublicadasDeTeste.SemEixosCongelados([primeira, VersoesPublicadasDeTeste.DoProcesso(processo)]);
    }

    /// <summary><c>RENDA_DECLARADA</c> depende da dependência dada, direto ou por um derivado intermediário.</summary>
    internal static IReadOnlyList<ConfiguracaoDerivacaoFato> Derivacoes(bool indireto, string dependencia) =>
        indireto
            ? [Derivado("RENDA_DECLARADA", "RENDA_INTERMEDIARIA"), Derivado("RENDA_INTERMEDIARIA", dependencia)]
            : [Derivado("RENDA_DECLARADA", dependencia)];

    internal static ConfiguracaoDerivacaoFato Derivado(string derivado, string dependencia) =>
        ConfiguracaoDerivacaoFato.Criar(
            derivado,
            [RegraDerivacaoConfigurada.Criar(0, "SIM", [CondicaoRegraDerivacao.Criar(0, dependencia, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!])
            .Value!;
}
