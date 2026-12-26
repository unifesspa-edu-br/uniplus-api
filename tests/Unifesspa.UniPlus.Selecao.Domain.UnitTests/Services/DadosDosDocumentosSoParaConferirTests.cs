namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>O documento que a análise documental só confere aparece, com o dado que explica por que ele foi pedido.</summary>
public sealed class DadosDosDocumentosSoParaConferirTests
{
    private const string CorOuRaca = "COR_RACA";
    private const string Deficiencia = "TIPO_DEFICIENCIA";
    private const string Escola = "TIPO_ESCOLA";
    private const string FaixaEtaria = "FAIXA_ETARIA";

    private static readonly EtapaProcesso PreAnalise = EtapasComPreAnaliseDeTeste.PreAnalise(1);
    private static readonly EtapaProcesso Analise = EtapasComPreAnaliseDeTeste.ComBanca(TipoDeBanca.AnaliseDocumental, 2, PreAnalise);
    private static readonly EtapaProcesso Heteroidentificacao = EtapasComPreAnaliseDeTeste.ComBanca(TipoDeBanca.Heteroidentificacao, 3, PreAnalise);
    private static readonly EtapaProcesso Biopsicossocial = EtapasComPreAnaliseDeTeste.ComBanca(TipoDeBanca.AvaliacaoBiopsicossocial, 4, PreAnalise);
    private static readonly DefinicaoFormulario SemPerguntas = new([], [], []);
    private static readonly RegraDeComprovacao Foto = Exigir(Heteroidentificacao.Id, ClassificacaoDeProtecao.Sensivel, (CorOuRaca, "PARDA"));
    private static readonly RegraDeComprovacao Laudo =
        Exigir(Biopsicossocial.Id, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA"), (FaixaEtaria, "18"));

    [Fact(DisplayName = "A foto e o laudo aparecem com a cor ou raça, o tipo de deficiência e a faixa etária que os exigem")]
    public void Documentos_SoParaConferir_AparecemComODado()
    {
        DocumentosDaEtapa apurados = Apurar([Foto, Laudo], (CorOuRaca, "PARDA"), (Deficiencia, "FISICA"), (FaixaEtaria, "18"));

        apurados.Documentos.Select(static documento => documento.Documento).Should().Equal(Foto.DocumentoExigido!, Laudo.DocumentoExigido!);
        apurados.Dados.DoCandidato.Should().BeEquivalentTo([CorOuRaca, Deficiencia, FaixaEtaria]);
        apurados.Dados.PorOcorrencia.Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado das exigências só para conferir entra na leitura e nas classes decididas")]
    public void Citacoes_SoParaConferir_SaoLidasEDecididas()
    {
        DadosQueAEtapaAnalisa daBanca = DaBanca([Foto, Laudo]);

        daBanca.CitacoesDosDocumentos(SemPerguntas).DoCandidato.Should().BeEquivalentTo([CorOuRaca, Deficiencia, FaixaEtaria]);
        daBanca.ClassesDosDados().Should().BeEquivalentTo([ClassificacaoDeProtecao.Sensivel, ClassificacaoDeProtecao.Pessoal]);
        daBanca.ClassesDosDocumentos().Should().Equal(ClassificacaoDeProtecao.Sensivel);
    }

    [Theory(DisplayName = "O dado que uma exigência da etapa e outra só para conferir citam sai, seja qual for a classe do documento da etapa")]
    [InlineData(ClassificacaoDeProtecao.Publico)]
    [InlineData(ClassificacaoDeProtecao.Pessoal)]
    public void DadoCitadoPelasDuas_Sai(ClassificacaoDeProtecao documentoDaEtapa)
    {
        RegraDeComprovacao daEtapa = Exigir(Analise.Id, documentoDaEtapa, (Escola, "PUBLICA"));
        RegraDeComprovacao soParaConferir = Exigir(Biopsicossocial.Id, ClassificacaoDeProtecao.Sensivel, (Escola, "PUBLICA"));

        DocumentosDaEtapa apurados = Apurar([daEtapa, soParaConferir], (Escola, "PUBLICA"));

        apurados.Documentos.Should().HaveCount(2);
        apurados.Dados.DoCandidato.Should().BeEquivalentTo([Escola]);
    }

    [Fact(DisplayName = "O laudo de quem não é pessoa com deficiência não aparece")]
    public void Laudo_DeQuemNaoTemDeficiencia_NaoAparece()
    {
        RegraDeComprovacao daEtapa = Exigir(Analise.Id, ClassificacaoDeProtecao.Pessoal);

        Apurar([daEtapa, Laudo], (Deficiencia, "NENHUMA"), (FaixaEtaria, "17")).Documentos
            .Should().ContainSingle().Which.Documento.Should().BeSameAs(daEtapa.DocumentoExigido);
    }

    private static DocumentosDaEtapa Apurar(RegraDeComprovacao[] exigencias, params (string Dado, string Valor)[] respostas) =>
        DaBanca(exigencias).ApurarComDocumentos(new(respostas.ToDictionary(static resposta => resposta.Dado,
            static resposta => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(resposta.Valor)), StringComparer.Ordinal), [], [], [], []),
            new Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>>(), new HashSet<Guid>()).Value!;

    private static DadosQueAEtapaAnalisa DaBanca(RegraDeComprovacao[] exigencias)
    {
        ConfiguracaoPublicada configuracao = Configuracao(exigencias);
        return new(null, ExigenciasDaBanca.De(configuracao, Analise.Bancas.Single()), configuracao,
            new Dictionary<string, ClassificacaoDeProtecao> { [FaixaEtaria] = ClassificacaoDeProtecao.Pessoal },
            FasePosteriorDeTeste.Nenhuma(configuracao));
    }

    private static ConfiguracaoPublicada Configuracao(RegraDeComprovacao[] exigencias)
    {
        FaseCronograma inscricao = FormularioDeTeste.FaseDeInscricao(1);
        FormularioProcesso formulario = FormularioProcesso.Criar(
            FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, inscricao.Id), CronogramaDoProcesso.Do([inscricao]), null,
            FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Inscricao)).Value!;
        ConfiguracaoPublicada comPerguntas = VersoesPublicadasDeTeste.Versao([formulario],
            [Campo(CorOuRaca, 1, "SENSIVEL"), Campo(Deficiencia, 2, "SENSIVEL"), Campo(Escola, 3, "PESSOAL")], fases: [inscricao]);
        return BancasDaChamadaDeTeste.Configuracao(BancasDaChamadaDeTeste.Fase(), [PreAnalise, Analise, Heteroidentificacao, Biopsicossocial],
            new Dictionary<string, string[]?>(), ConfiguracaoPublicadaDeTeste.ComExigencias(comPerguntas, exigencias));
    }

    private static DadoColetado Campo(string codigo, int ordem, string classe) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).ComClassificacao(classe).Construir();
}
