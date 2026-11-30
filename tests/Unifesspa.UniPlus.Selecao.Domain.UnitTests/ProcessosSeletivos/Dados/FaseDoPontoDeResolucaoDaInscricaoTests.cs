namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

/// <summary>
/// O dado que o catálogo situa na inscrição fica conhecido na fase que ancora o período de inscrição, a de menor ordem entre as
/// que coletam inscrição, qualquer que seja o código dela (UNI-REQ-0151); sem fase que colete inscrição, o cronograma não tem o
/// ponto em que o dado se resolve. Vale igual para a regra de formulário e para a exigência de documento.
/// </summary>
public sealed class FaseDoPontoDeResolucaoDaInscricaoTests
{
    private const string Dado = "data_de_nascimento";

    private static readonly CatalogoDosDadosCitados CatalogoComODadoNaInscricao =
        new(new Dictionary<string, string> { [Dado] = PontoDeResolucaoDaInscricao.Codigo }, [], new Dictionary<string, IReadOnlyCollection<string>>());

    private static (ConhecimentoDosDados Conhecimento, PontoDeUso Ponto) NoFormularioDaFase(FaseCronograma fase, params FaseCronograma[] cronograma)
    {
        FormularioDeclarado formulario = ColetaDeTeste.Obrigatorio("FORMULARIO", fase);
        return (new ConhecimentoDosDados([ColetaDeTeste.Coleta(formulario, Dado)], CatalogoComODadoNaInscricao, cronograma), new PontoDeUso(fase, formulario));
    }

    [Fact(DisplayName = "Na regra do formulário, o dado da inscrição é conhecido na fase de outro código que coleta inscrição")]
    public void Formulario_FaseDeOutroCodigoQueColetaInscricao_EConhecido()
    {
        FaseCronograma resultado = FaseDeTeste.Criar(1, "RESULTADO_FINAL", coletaInscricao: true);
        (ConhecimentoDosDados conhecimento, PontoDeUso ponto) = NoFormularioDaFase(resultado, resultado);

        conhecimento.NoPonto(Dado, ponto).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "Na regra do formulário, sem fase que colete inscrição, o dado da inscrição é recusado como fora do cronograma")]
    public void Formulario_SemFaseQueColetaInscricao_Recusa()
    {
        FaseCronograma habilitacao = FaseDeTeste.Criar(1, "HABILITACAO");
        (ConhecimentoDosDados conhecimento, PontoDeUso ponto) = NoFormularioDaFase(habilitacao, habilitacao);

        conhecimento.NoPonto(Dado, ponto).Should().Be(ConhecimentoDoDadoNoPonto.FaseDoCatalogoForaDoCronograma);
    }

    [Fact(DisplayName = "Na regra do formulário, com duas fases que coletam inscrição, vale a de menor ordem")]
    public void Formulario_DuasFasesQueColetamInscricao_ValeADeMenorOrdem()
    {
        FaseCronograma antesDasDuas = FaseDeTeste.Criar(1, "ISENCAO");
        FaseCronograma primeira = FaseDeTeste.Criar(2, "INSCRICAO", coletaInscricao: true);
        FaseCronograma entreAsDuas = FaseDeTeste.Criar(3, "HABILITACAO");
        FaseCronograma segunda = FaseDeTeste.Criar(4, "REMANEJAMENTO", coletaInscricao: true);

        (ConhecimentoDosDados depois, PontoDeUso pontoDepois) = NoFormularioDaFase(entreAsDuas, antesDasDuas, primeira, entreAsDuas, segunda);
        (ConhecimentoDosDados antes, PontoDeUso pontoAntes) = NoFormularioDaFase(antesDasDuas, antesDasDuas, primeira, entreAsDuas, segunda);

        depois.NoPonto(Dado, pontoDepois).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
        antes.NoPonto(Dado, pontoAntes).Should().Be(ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior);
    }

    [Fact(DisplayName = "Na exigência de documento, o dado da inscrição é conhecido na fase de outro código que coleta inscrição")]
    public void Exigencia_FaseDeOutroCodigoQueColetaInscricao_EConhecido()
    {
        FaseCronograma resultado = FaseDeTeste.Criar(1, "RESULTADO_FINAL", coletaInscricao: true);
        (ConhecimentoDosDados conhecimento, PontoDeUso ponto) = NoFormularioDaFase(resultado, resultado);

        ConhecimentoNaExigencia naExigencia = conhecimento.NaExigencia(Dado, ponto);

        naExigencia.Conhecido.Should().BeTrue();
        naExigencia.RecusaDaFase.Should().BeNull();
    }

    [Fact(DisplayName = "Na exigência de documento, sem fase que colete inscrição, o dado da inscrição é recusado com o ponto de resolução fora do cronograma")]
    public void Exigencia_SemFaseQueColetaInscricao_Recusa()
    {
        FaseCronograma habilitacao = FaseDeTeste.Criar(1, "HABILITACAO");
        (ConhecimentoDosDados conhecimento, PontoDeUso ponto) = NoFormularioDaFase(habilitacao, habilitacao);

        conhecimento.NaExigencia(Dado, ponto).RecusaDaFase!.Code.Should().Be(DocumentoExigidoErrorCodes.PontoResolucaoForaDoCronograma);
    }

    [Fact(DisplayName = "Na exigência de documento, com duas fases que coletam inscrição, vale a de menor ordem")]
    public void Exigencia_DuasFasesQueColetamInscricao_ValeADeMenorOrdem()
    {
        FaseCronograma antesDasDuas = FaseDeTeste.Criar(1, "ISENCAO");
        FaseCronograma primeira = FaseDeTeste.Criar(2, "INSCRICAO", coletaInscricao: true);
        FaseCronograma entreAsDuas = FaseDeTeste.Criar(3, "HABILITACAO");
        FaseCronograma segunda = FaseDeTeste.Criar(4, "REMANEJAMENTO", coletaInscricao: true);

        (ConhecimentoDosDados depois, PontoDeUso pontoDepois) = NoFormularioDaFase(entreAsDuas, antesDasDuas, primeira, entreAsDuas, segunda);
        (ConhecimentoDosDados antes, PontoDeUso pontoAntes) = NoFormularioDaFase(antesDasDuas, antesDasDuas, primeira, entreAsDuas, segunda);

        depois.NaExigencia(Dado, pontoDepois).RecusaDaFase.Should().BeNull();
        antes.NaExigencia(Dado, pontoAntes).RecusaDaFase!.Code.Should().Be(DocumentoExigidoErrorCodes.DadoResolvidoEmFasePosterior);
    }
    [Fact(DisplayName = "Formulario: fase de outro código coleta antes da inscrição que também coleta")]
    public void Formulario_OutroCodigoAntesDaInscricao_UsaFaseQueColeta()
    {
        FaseCronograma primeira = FaseDeTeste.Criar(1, "RESULTADO_FINAL", coletaInscricao: true);
        FaseCronograma meio = FaseDeTeste.Criar(2, "HABILITACAO");
        FaseCronograma ultima = FaseDeTeste.Criar(3, "INSCRICAO", coletaInscricao: true);
        (ConhecimentoDosDados conhecimento, PontoDeUso ponto) = NoFormularioDaFase(meio, primeira, meio, ultima);

        conhecimento.NoPonto(Dado, ponto).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "Formulario: fase de inscrição sem coleta não define o ponto de resolução")]
    public void Formulario_InscricaoNaoColeta_UsaFaseQueColeta()
    {
        FaseCronograma primeira = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: false);
        FaseCronograma meio = FaseDeTeste.Criar(2, "HABILITACAO");
        FaseCronograma ultima = FaseDeTeste.Criar(3, "RESULTADO_FINAL", coletaInscricao: true);
        (ConhecimentoDosDados conhecimento, PontoDeUso ponto) = NoFormularioDaFase(meio, primeira, meio, ultima);

        conhecimento.NoPonto(Dado, ponto).Should().Be(ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior);
    }

    [Fact(DisplayName = "Exigencia: fase de outro código coleta antes da inscrição que também coleta")]
    public void Exigencia_OutroCodigoAntesDaInscricao_UsaFaseQueColeta()
    {
        FaseCronograma primeira = FaseDeTeste.Criar(1, "RESULTADO_FINAL", coletaInscricao: true);
        FaseCronograma meio = FaseDeTeste.Criar(2, "HABILITACAO");
        FaseCronograma ultima = FaseDeTeste.Criar(3, "INSCRICAO", coletaInscricao: true);
        (ConhecimentoDosDados conhecimento, PontoDeUso ponto) = NoFormularioDaFase(meio, primeira, meio, ultima);

        conhecimento.NaExigencia(Dado, ponto).RecusaDaFase.Should().BeNull();
    }

    [Fact(DisplayName = "Exigencia: fase de inscrição sem coleta não define o ponto de resolução")]
    public void Exigencia_InscricaoNaoColeta_UsaFaseQueColeta()
    {
        FaseCronograma primeira = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: false);
        FaseCronograma meio = FaseDeTeste.Criar(2, "HABILITACAO");
        FaseCronograma ultima = FaseDeTeste.Criar(3, "RESULTADO_FINAL", coletaInscricao: true);
        (ConhecimentoDosDados conhecimento, PontoDeUso ponto) = NoFormularioDaFase(meio, primeira, meio, ultima);

        conhecimento.NaExigencia(Dado, ponto).RecusaDaFase!.Code.Should().Be(DocumentoExigidoErrorCodes.DadoResolvidoEmFasePosterior);
    }

}
