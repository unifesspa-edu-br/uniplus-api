namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

public sealed class ConsultaDosRecursosTests
{
    [Fact(DisplayName = "Com o prazo aberto, a lista mostra o resultado, a decisão contestável e que se pode apresentar")]
    public async Task Listar_PrazoAberto_PodeApresentar()
    {
        CenarioDoRecurso cenario = new();

        RecursoDaInscricaoDto item = (await cenario.Listar()).Should().ContainSingle().Subject;

        item.Resultado.TipoCodigo.Should().Be("RESULTADO_CLASSIFICACAO");
        item.Prazo.EncerraEm.Should().Be(CenarioDoRecurso.Fim);
        item.DecisoesContestaveis.Should().ContainSingle().Which.Should().Match<DecisaoContestavelDto>(d =>
            d.Decisao == CenarioDoRecurso.Classificacao && d.Descricao == "Classificação" && !d.Contestada);
        (item.PodeApresentar, item.PodeAlterar, item.Recurso, item.Impedimento).Should().Be((true, false, null, null));
    }

    [Fact(DisplayName = "Depois de apresentar, a lista mostra a versão e que se pode alterar")]
    public async Task Listar_ComRecurso_PodeAlterar()
    {
        CenarioDoRecurso cenario = new();
        await cenario.Apresentar(CenarioDoRecurso.Pedido());

        RecursoDaInscricaoDto item = (await cenario.Listar()).Single();

        item.Recurso!.VersaoAtual.Should().Be(1);
        item.DecisoesContestaveis.Single().Contestada.Should().BeTrue();
        (item.PodeApresentar, item.PodeAlterar).Should().Be((false, true));
    }

    [Fact(DisplayName = "O prazo encerrado aparece com o motivo")]
    public async Task Listar_PrazoEncerrado_MostraOImpedimento()
    {
        CenarioDoRecurso cenario = new();
        cenario.Relogio.SetUtcNow(CenarioDoRecurso.Fim);

        RecursoDaInscricaoDto item = (await cenario.Listar()).Single();

        item.PodeApresentar.Should().BeFalse();
        item.Impedimento!.Codigo.Should().Be(RecursoErrorCodes.ForaDoPrazo);
    }

    [Fact(DisplayName = "O prazo de um resultado de que a pessoa não participou não aparece")]
    public async Task Listar_SemParticipar_NaoMostraOPrazo() =>
        (await new CenarioDoRecurso(enviada: false).Listar()).Should().BeEmpty();

    [Fact(DisplayName = "O resultado que o sistema ainda não sabe responder aparece com o motivo")]
    public async Task Listar_EditalComHomologacao_MostraOImpedimento() =>
        (await new CenarioDoRecurso(comHomologacao: true).Listar()).Single().Impedimento!.Codigo
            .Should().Be(RecursoErrorCodes.ResultadoAindaNaoDisponivel);

    [Fact(DisplayName = "O formulário vem do edital que rege o prazo, sem prazo próprio")]
    public async Task ObterFormulario_QuemPodeRecorrer_RecebeOFormulario()
    {
        Result<FormularioDoRecursoDto> resposta = await new CenarioDoRecurso().ObterFormulario();

        resposta.Value!.Formulario.Codigo.Should().Be(CenarioDoRecurso.Formulario);
        (resposta.Value.Formulario.PrazoDeEnvio.Inicio, resposta.Value.Formulario.PrazoDeEnvio.Fim).Should().Be((null, null));
        resposta.Value.Prazo.EncerraEm.Should().Be(CenarioDoRecurso.Fim);
    }
}
