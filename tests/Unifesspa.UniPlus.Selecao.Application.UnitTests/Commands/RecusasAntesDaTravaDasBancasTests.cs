namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RecusasAntesDaTravaDasBancasTests
{
    [Fact]
    public async Task Handle_PrecondicaoVencidaComBancaRetirada_RecusaSemTravar()
    {
        CenarioDaTravaDasBancasNaRetificacao cenario = new();
        Result<string> resposta = await cenario.RetificarAsync(retirar: true, PrecondicaoIfMatch.DeTags(["\"vencido\""]));

        resposta.Error!.Code.Should().Be(PrecondicaoErrorCodes.Falhou);
        await cenario.Composicao.DidNotReceiveWithAnyArgs().TravarParaRetiradaAsync(default!, default);
    }

    [Fact]
    public async Task Handle_MotivoAusenteComBancaRetirada_RecusaEstadoSemTravar()
    {
        CenarioDaTravaDasBancasNaRetificacao cenario = new();
        Result<string> resposta = await cenario.RetificarAsync(retirar: true, PrecondicaoIfMatch.DeTags(["\"vencido\""]), "  ");

        resposta.Errors.Should().ContainSingle().Which.Field.Should().Be("motivo");
        await cenario.Composicao.DidNotReceiveWithAnyArgs().TravarParaRetiradaAsync(default!, default);
    }
}
