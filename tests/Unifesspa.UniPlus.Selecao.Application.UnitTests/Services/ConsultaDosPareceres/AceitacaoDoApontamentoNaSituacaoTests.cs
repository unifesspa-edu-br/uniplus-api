namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A situação diz se o cálculo aceita que se aponte erro, com a mesma resposta que o registro do apontamento daria.</summary>
public sealed class AceitacaoDoApontamentoNaSituacaoTests
{
    [Fact(DisplayName = "O cálculo que parou num empate aceita apontamento de erro e não aceita parecer")]
    public async Task SituacaoAsync_CalculoInterrompido_AceitaSoOApontamento()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Parecer.Calcular(ResultadosDaClassificacaoDeTeste.Interrompida(c.Parecer.Pessoas[..3]));

        PareceresDoCalculo situacao = await c.SituacaoAsync();

        situacao.Recusa.Should().NotBeNull();
        situacao.RecusaDoApontamento.Should().BeNull();
        (await ApontarAsync(c)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O cálculo substituído não aceita apontamento, com o erro que o registro daria")]
    public async Task SituacaoAsync_CalculoSubstituido_MesmaRecusaDoRegistro()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Parecer.MaisRecente(Guid.NewGuid());

        PareceresDoCalculo situacao = await c.SituacaoAsync();

        (await ApontarAsync(c)).Errors.Select(static recusa => recusa.Error).Should().Equal(situacao.RecusaDoApontamento!);
    }

    [Fact(DisplayName = "O resultado publicado não aceita apontamento, com o erro que o registro daria")]
    public async Task SituacaoAsync_ResultadoPublicado_MesmaRecusaDoRegistro()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Parecer.Publicar(c.Parecer.Calculo.ItemDoEdital);

        PareceresDoCalculo situacao = await c.SituacaoAsync(publicado: true);

        situacao.RecusaDoApontamento!.Code.Should().Be(ApontamentoDaClassificacaoErrorCodes.ResultadoJaPublicado);
        (await ApontarAsync(c)).Errors.Select(static recusa => recusa.Error).Should().Equal(situacao.RecusaDoApontamento!);
    }

    private static Task<Result<ReciboDoApontamentoDto>> ApontarAsync(CenarioDaConsultaDosPareceres c)
    {
        CenarioDoApontamento apontamento = new(c.Parecer);
        return apontamento.Registro().RegistrarAsync(apontamento.Comando(), CenarioDoParecerDaClassificacao.Instante, default);
    }
}
