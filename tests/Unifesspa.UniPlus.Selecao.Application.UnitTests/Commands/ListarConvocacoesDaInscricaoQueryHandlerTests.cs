namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A lista das convocações da candidata: o curso de cada uma e a situação de cada formulário.</summary>
public sealed class ListarConvocacoesDaInscricaoQueryHandlerTests
{
    [Fact(DisplayName = "A convocação traz o curso como a versão fixada na chamada o oferta")]
    public async Task Listar_TrazONomeDaOfertaNaVersao()
    {
        CenarioDoRascunhoDaConvocacao cenario = new();

        ConvocacaoDaInscricaoDto convocacao = await UnicaAsync(cenario);

        convocacao.NomeDoCurso.Should().Be(cenario.Oferta.Nome).And.Contain(cenario.Oferta.CursoNome);
    }

    [Fact(DisplayName = "A oferta que a versão fixada não tem é defeito, e não convocação sem nome de curso")]
    public async Task Listar_OfertaForaDaVersao_Lanca()
    {
        CenarioDoRascunhoDaConvocacao cenario = new() { OfertaConvocada = Guid.CreateVersion7() };

        Func<Task> listar = () => cenario.ListarAsync();

        await listar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory(DisplayName = "O formulário enviado em outra convocação consta como já enviado, sem envio nesta e sem rascunho")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_EnviadoEmOutraConvocacao(bool jaEnviado)
    {
        CenarioDoRascunhoDaConvocacao cenario = new() { JaEnviado = jaEnviado };

        FormularioDaConvocacaoResumoDto formulario = (await UnicaAsync(cenario)).Formularios.Should().ContainSingle().Which;

        formulario.JaEnviado.Should().Be(jaEnviado);
        formulario.Situacao.Should().BeNull();
        formulario.EnviadoEm.Should().BeNull();
        formulario.SituacaoDoPrazo.Codigo.Should().Be("ABERTO");
        formulario.AceitaRascunho.Should().Be(!jaEnviado);
        formulario.AceitaEnvio.Should().Be(!jaEnviado);
        formulario.ImpedimentosDoEnvio.Select(static impedimento => impedimento.Codigo).Should().Equal(
            jaEnviado ? [PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao] : []);
    }

    [Fact(DisplayName = "Fora do prazo, o formulário diz que não aceita o envio e por quê")]
    public async Task Listar_PrazoEncerrado_NaoAceitaEnvio()
    {
        CenarioDoRascunhoDaConvocacao cenario = new();
        cenario.Agora = cenario.Agora.AddYears(1);

        FormularioDaConvocacaoResumoDto formulario = (await UnicaAsync(cenario)).Formularios.Should().ContainSingle().Which;

        formulario.AceitaEnvio.Should().BeFalse();
        formulario.ImpedimentosDoEnvio.Should().ContainSingle()
            .Which.Codigo.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
    }

    private static async Task<ConvocacaoDaInscricaoDto> UnicaAsync(CenarioDoRascunhoDaConvocacao cenario) =>
        (await cenario.ListarAsync()).Value!.Should().ContainSingle().Which;
}
