namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ApoioDoFormularioApresentado;

/// <summary>O que o <see cref="ObterFormularioApresentadoQueryHandler"/> serve do envelope congelado além do grafo: o código do formulário pedido, a data de referência dos fatos e o fuso do envio.</summary>
public sealed class ObterFormularioApresentadoPressupostosTests
{
    [Fact(DisplayName = "Processo sem o formulário do código pedido não serve formulário")]
    public async Task Handle_SemFormularioDoCodigo_NaoEncontrado()
    {
        Guid processoId = Guid.CreateVersion7();

        Result<FormularioApresentadoDoProcessoDto> resultado = await HandleAsync(
            processoId, """{"documentosExigidos": {"datasDeReferenciaDosDados": []}}""",
            EnvelopeCom(Formulario(FormularioDeTeste.CodigoDaInscricao, null, comComprovacao: false)), "HABILITACAO");

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Theory(DisplayName = "Código de formulário fora do formato não designa formulário: é o mesmo não encontrado do formulário ausente")]
    [InlineData("inscricao")]
    [InlineData("formulário")]
    [InlineData("1INSCRICAO")]
    public async Task Handle_CodigoForaDoFormato_NaoEncontrado(string codigo)
    {
        Guid processoId = Guid.CreateVersion7();

        Result<FormularioApresentadoDoProcessoDto> resultado = await HandleAsync(
            processoId, """{"documentosExigidos": {"datasDeReferenciaDosDados": []}}""",
            EnvelopeCom(Formulario(FormularioDeTeste.CodigoDaInscricao, null, comComprovacao: false)), codigo);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact(DisplayName = "As datas de referência saem da configuração reidratada")]
    public async Task Handle_DatasReferenciaFatos_SaemDoEnvelope()
    {
        Guid processoId = Guid.CreateVersion7();
        EnvelopeReidratado envelope = EnvelopeComDatas(
            [new("FAIXA_ETARIA", new DateOnly(2026, 1, 31), null)],
            Formulario(FormularioDeTeste.CodigoDaInscricao, null, comComprovacao: false));

        Result<FormularioApresentadoDoProcessoDto> resultado = await HandleAsync(
            processoId, """{"documentosExigidos": {"datasDeReferenciaDosDados": []}}""", envelope, FormularioDeTeste.CodigoDaInscricao);

        resultado.Value!.Formulario.Pressupostos.DatasDeReferenciaDosDados.Should().ContainSingle()
            .Which.Data.Should().Be(new DateOnly(2026, 1, 31));
    }

    [Fact(DisplayName = "O formulário publica o fuso em que se conta o dia do envio: o do período de inscrição")]
    public async Task Handle_FusoDoEnvio_EODaJanela()
    {
        Guid processoId = Guid.CreateVersion7();

        Result<FormularioApresentadoDoProcessoDto> resultado = await HandleAsync(
            processoId, """{"documentosExigidos": {"datasDeReferenciaDosDados": []}}""",
            EnvelopeCom(Formulario(FormularioDeTeste.CodigoDaInscricao, null, comComprovacao: false)), FormularioDeTeste.CodigoDaInscricao);

        resultado.Value!.Formulario.Pressupostos.FusoDoEnvio.Should().Be("America/Belem");
    }
}
