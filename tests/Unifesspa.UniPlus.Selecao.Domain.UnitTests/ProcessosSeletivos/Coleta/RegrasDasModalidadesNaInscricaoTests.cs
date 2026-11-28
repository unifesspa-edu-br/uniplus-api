namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

/// <summary>
/// No processo com inscrição pelo sistema, a regra de aplicabilidade de cada modalidade ofertada cita só
/// fatos conhecidos ao fim da fase que coleta inscrição (UNI-REQ-0076, UNI-REQ-0075). O fato que só fica
/// conhecido depois, como o grupo da convocação, é recusado com a modalidade e o fato identificados.
/// </summary>
public sealed class RegrasDasModalidadesNaInscricaoTests
{
    private static readonly ProcessoDosFormularios PeloSistema = new(InscricaoPeloSistema: true, CobraTaxa: false, PrimeiraFaseDepoisDaImportacaoId: null);

    private readonly FaseCronograma _inscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
    private readonly FaseCronograma _isencao = FaseDeTeste.Criar(2, "ISENCAO", coletaSolicitacaoIsencao: true);
    private readonly FaseCronograma _convocacao = FaseDeTeste.Criar(6, "CONVOCACAO");

    private ConhecimentoDosFatos Conhecimento(params ColetaDoFormulario[] coletas) =>
        new(
            coletas,
            new CatalogoDosFatosCitados(
                new Dictionary<string, string> { ["grupo_da_convocacao"] = "CONVOCACAO" },
                ["renda_per_capita"],
                new Dictionary<string, IReadOnlyCollection<string>> { ["ensino_medio_publico"] = ["origem_escolar"] }),
            [_inscricao, _isencao, _convocacao]);

    private static readonly Dictionary<string, IReadOnlyCollection<string>> DerivadosComRamosCompartilhados = new()
    {
        ["a"] = ["b", "c"],
        ["b"] = ["d"],
        ["c"] = ["d"],
        ["d"] = ["origem_escolar"],
    };

    private static IReadOnlyList<RegraDaModalidadeOfertada> Modalidade(params string[] dados) => [new(0, 0, dados)];

    [Fact(DisplayName = "A regra que cita fato coletado pelo formulário da inscrição é aceita")]
    public void FatoDoFormularioDaInscricao_Aceita()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar", "cor_ou_raca");

        RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, Conhecimento(inscricao), Modalidade("origem_escolar", "cor_ou_raca")).Should().BeEmpty();
    }

    [Fact(DisplayName = "A regra que cita fato derivado do formulário da inscrição é aceita")]
    public void FatoDerivadoDaInscricao_Aceita()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");

        RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, Conhecimento(inscricao), Modalidade("ensino_medio_publico")).Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado que só fica conhecido depois da inscrição é recusado na ocorrência da modalidade, com o dado só na origem")]
    public void FatoDeFasePosterior_RecusaNaOcorrenciaDaModalidade()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");

        FieldError recusa = RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, Conhecimento(inscricao), Modalidade("origem_escolar", "grupo_da_convocacao")).Single();

        recusa.Field.Should().Be("distribuicaoVagas[0].modalidadeIds[0]");
        recusa.Origem.Should().Be("grupo_da_convocacao");
        recusa.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaFatoNaoColetado);
        recusa.Error.Message.Should().NotContain("grupo_da_convocacao").And.NotContain("AC_PPI");
    }

    [Fact(DisplayName = "O fato só de formulário facultativo é recusado")]
    public void FatoDeFacultativo_Recusa()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");
        ColetaDoFormulario pedido = ColetaDeTeste.Coleta(ColetaDeTeste.Facultativo("PEDIDO", _isencao), "fundamento_da_isencao");

        RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, Conhecimento(inscricao, pedido), Modalidade("fundamento_da_isencao"))
            .Should().ContainSingle().Which.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaFatoNaoColetado);
    }

    [Fact(DisplayName = "O fato de formulário obrigatório de fase anterior à inscrição, que não a coleta, é recusado")]
    public void FatoDeFormularioForaDaInscricao_Recusa()
    {
        FaseCronograma anterior = FaseDeTeste.Criar(1, "PREPARACAO");
        FaseCronograma inscricaoPosterior = FaseDeTeste.Criar(3, "INSCRICAO_TARDIA", coletaInscricao: true);
        ColetaDoFormulario previo = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("PREVIO", anterior), "fato_previo");
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", inscricaoPosterior), "origem_escolar");
        ConhecimentoDosFatos conhecimento = new(
            [previo, inscricao],
            new CatalogoDosFatosCitados(new Dictionary<string, string>(), [], new Dictionary<string, IReadOnlyCollection<string>>()),
            [anterior, inscricaoPosterior]);

        RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, conhecimento, Modalidade("fato_previo"))
            .Should().ContainSingle().Which.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaFatoNaoColetado);
    }

    [Fact(DisplayName = "O derivado cujos ramos compartilham outro derivado da inscrição é aceito")]
    public void DerivadoComDependenciaCompartilhada_Aceita()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");
        ConhecimentoDosFatos conhecimento = new([inscricao], new CatalogoDosFatosCitados(new Dictionary<string, string>(), [], DerivadosComRamosCompartilhados), [_inscricao]);

        RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, conhecimento, Modalidade("a")).Should().BeEmpty();
    }

    [Fact(DisplayName = "O fato resolvido pelo sistema, sem formulário da inscrição, é recusado")]
    public void FatoResolvidoPeloSistema_Recusa()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");
        ConhecimentoDosFatos conhecimento = new(
            [inscricao],
            new CatalogoDosFatosCitados(new Dictionary<string, string> { ["atributo_do_sistema"] = "INSCRICAO" }, [], new Dictionary<string, IReadOnlyCollection<string>>()),
            [_inscricao]);

        RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, conhecimento, Modalidade("atributo_do_sistema"))
            .Should().ContainSingle().Which.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaFatoNaoColetado);
    }

    [Fact(DisplayName = "O fato declarado que nenhum formulário coleta é recusado")]
    public void FatoDeclaradoSemFormulario_Recusa()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");

        RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, Conhecimento(inscricao), Modalidade("renda_per_capita"))
            .Should().ContainSingle().Which.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.RegraDeModalidadeCitaFatoNaoColetado);
    }

    [Fact(DisplayName = "O processo de resultado importado não é conferido")]
    public void ResultadoImportado_NaoEConferido()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");

        RegrasDasModalidadesNaInscricao.Conferir(PeloSistema with { InscricaoPeloSistema = false }, Conhecimento(inscricao), Modalidade("grupo_da_convocacao"))
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "O processo sem vagas por modalidade não é conferido")]
    public void SemModalidades_NaoEConferido()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");

        RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, Conhecimento(inscricao), []).Should().BeEmpty();
    }

    [Fact(DisplayName = "Cada ocorrência e cada dado recusado saem juntos, na ordem das ofertas")]
    public void Recusas_SeAcumulam()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");

        IReadOnlyList<FieldError> recusas = RegrasDasModalidadesNaInscricao.Conferir(
            PeloSistema,
            Conhecimento(inscricao),
            [new RegraDaModalidadeOfertada(0, 1, ["grupo_da_convocacao"]), new RegraDaModalidadeOfertada(1, 0, ["grupo_da_convocacao", "renda_per_capita"])]);

        recusas.Select(static recusa => recusa.Field).Should().Equal(
            "distribuicaoVagas[0].modalidadeIds[1]", "distribuicaoVagas[1].modalidadeIds[0]", "distribuicaoVagas[1].modalidadeIds[0]");
        recusas.Select(static recusa => recusa.Origem).Should().Equal("grupo_da_convocacao", "grupo_da_convocacao", "renda_per_capita");
    }

    [Fact(DisplayName = "A terceira ocorrência que cita o grupo da convocação aponta a posição dela, sem o código da modalidade no campo")]
    public void TresOcorrencias_ApontaATerceira()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");
        // As modalidades da oferta, na ordem: AC, AC_PPI, AC_PCD; só a terceira cita dado que a inscrição não conhece.
        RegraDaModalidadeOfertada[] ocorrencias =
        [
            new(0, 0, ["origem_escolar"]),
            new(0, 1, ["origem_escolar"]),
            new(0, 2, ["grupo_da_convocacao"]),
        ];

        ConhecimentoDosFatos conhecimento = Conhecimento(inscricao);
        FieldError recusa = RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, conhecimento, ocorrencias).Single();

        recusa.Field.Should().Be("distribuicaoVagas[0].modalidadeIds[2]");
        PonteiroNoDocumento.Converter(recusa.Field, conhecimento.Origem).Should().Be("/distribuicaoVagas/0/modalidades/2/codigo");
        recusa.Field.Should().NotContain("AC_PCD");
    }

    [Fact(DisplayName = "A mesma declaração em outra ordem das ofertas aponta a oferta pela posição em que o documento a trouxe")]
    public void OutraOrdemDasOfertas_SegueAModalidade()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");
        // O documento trouxe a oferta "B" primeiro e a "A" depois; a ordem canônica é alfabética: a posição canônica 0 veio em 1.
        OrigemNoDocumento origem = OrigemNoDocumento.DaLista(
            "distribuicaoVagas", [("B", 0), ("A", 1)], static itens => itens.OrderBy(static oferta => oferta, StringComparer.Ordinal), []);
        ConhecimentoDosFatos conhecimento = Conhecimento(inscricao) with { Origem = origem };

        IReadOnlyList<FieldError> recusas = RegrasDasModalidadesNaInscricao.Conferir(
            PeloSistema, conhecimento, [new RegraDaModalidadeOfertada(0, 2, ["grupo_da_convocacao"]), new RegraDaModalidadeOfertada(1, 0, ["renda_per_capita"])]);

        recusas.Select(static recusa => recusa.Field).Should().Equal("distribuicaoVagas[1].modalidadeIds[0]", "distribuicaoVagas[0].modalidadeIds[2]");
        PonteiroNoDocumento.Converter(recusas, origem).Select(static recusa => recusa.Field).Should().Equal(
            "/distribuicaoVagas/0/modalidades/0/codigo", "/distribuicaoVagas/1/modalidades/2/codigo");
    }

    [Fact(DisplayName = "A ocorrência sem dado citado não gera causa")]
    public void OcorrenciaSemDadoCitado_NaoRecusa()
    {
        ColetaDoFormulario inscricao = ColetaDeTeste.Coleta(ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao), "origem_escolar");

        RegrasDasModalidadesNaInscricao.Conferir(PeloSistema, Conhecimento(inscricao), [new RegraDaModalidadeOfertada(0, 0, [])]).Should().BeEmpty();
    }
}
