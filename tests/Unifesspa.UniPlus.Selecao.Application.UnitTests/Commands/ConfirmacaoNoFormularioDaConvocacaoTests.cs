namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed class ConfirmacaoNoFormularioDaConvocacaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Abrir_ComOuSemCampo_DevolveConfirmacaoQuandoPedida(bool comCampo)
    {
        CenarioDaConfirmacaoDoEmail cenario = new(comCampo);
        cenario.Salvar(CenarioDaConfirmacaoDoEmail.Endereco);

        Result<FormularioDaConvocacaoDto> resultado = await cenario.Convocacao.AbrirAsync();

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        (resultado.Value!.ConfirmacaoDoEmail is not null).Should().Be(comCampo);
        if (comCampo) resultado.Value.ConfirmacaoDoEmail!.Situacao.Codigo.Should().Be("AGUARDANDO_CONFIRMACAO");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Salvar_ComOuSemCampo_DevolveConfirmacaoQuandoPedida(bool comCampo)
    {
        CenarioDaConfirmacaoDoEmail cenario = new(comCampo);
        cenario.Salvar(CenarioDaConfirmacaoDoEmail.Endereco);
        cenario.Convocacao.ConvocacaoPedida = cenario.Convocacao.ConvocacaoId;
        cenario.Convocacao.Precondicao = cenario.Convocacao.PrecondicaoAtual;

        Result<FormularioDaConvocacaoDto> resultado = await cenario.Convocacao.SalvarComRespostaAsync();

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        (resultado.Value!.ConfirmacaoDoEmail is not null).Should().Be(comCampo);
        if (comCampo) resultado.Value.ConfirmacaoDoEmail!.Situacao.Codigo.Should().Be("AGUARDANDO_CONFIRMACAO");
    }

    [Fact(DisplayName = "Ao falhar a leitura do fuso, não consulta a confirmação")]
    public async Task Abrir_FusoIndisponivel_NaoConsultaConfirmacao()
    {
        CenarioDaConfirmacaoDoEmail cenario = new();
        DomainError erro = new("fuso_indisponivel", "Fuso institucional indisponível.");
        cenario.Convocacao.Fuso.Resolver().Returns(Result<TimeZoneInfo>.Failure(erro));

        Result<FormularioDaConvocacaoDto> resultado = await cenario.Convocacao.AbrirAsync();

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(erro.Code);
        await cenario.Confirmacoes.DidNotReceiveWithAnyArgs().ListarDaConvocacaoAsync(default, default);
    }

    [Fact]
    public async Task PedirEConferir_CampoPedido_TravamAntesDeListar()
    {
        CenarioDaConfirmacaoDoEmail cenario = new();
        await cenario.PedirAsync();
        await cenario.ConfirmarAsync("12345678");

        Received.InOrder(() =>
        {
            _ = cenario.Trava.TravarAsync(cenario.Convocacao.InscricaoId, Arg.Any<CancellationToken>());
            _ = cenario.Confirmacoes.ListarDaConvocacaoAsync(cenario.Convocacao.ConvocacaoId, Arg.Any<CancellationToken>());
            _ = cenario.Trava.TravarAsync(cenario.Convocacao.InscricaoId, Arg.Any<CancellationToken>());
            _ = cenario.Confirmacoes.ListarDaConvocacaoAsync(cenario.Convocacao.ConvocacaoId, Arg.Any<CancellationToken>());
        });
    }
}
