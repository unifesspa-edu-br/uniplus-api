namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ValidadeDaConfirmacaoDasNotasTests
{
    private static readonly DateTimeOffset ConfirmadaEm = new(2027, 1, 21, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Antes = ConfirmadaEm.AddDays(-1);
    private static readonly DateTimeOffset LogoDepois = ConfirmadaEm.AddMicroseconds(1);

    private static readonly ConfirmacaoDaImportacaoDasNotas Confirmacao = ConfirmacaoDaImportacaoDasNotas.Registrar(
        Guid.CreateVersion7(), Guid.CreateVersion7(), new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7()),
        new("conta-ficticia", null, ConfirmadaEm), null);

    [Fact]
    public void MotivoDeNaoValer_SemArquivoConflitoNemEnvio_Vale() =>
        Motivo(new(null, null, null, Antes)).Should().BeNull();

    [Fact]
    public void MotivoDeNaoValer_TudoAntesDaConfirmacao_Vale() =>
        Motivo(new(Antes, Antes, Antes, Antes)).Should().BeNull();

    [Fact]
    public void MotivoDeNaoValer_TudoNoMesmoInstanteDaConfirmacao_Vale() =>
        Motivo(new(ConfirmadaEm, ConfirmadaEm, ConfirmadaEm, ConfirmadaEm)).Should().BeNull();

    [Fact]
    public void MotivoDeNaoValer_ArquivoRecebidoUmMicrossegundoDepois_NaoVale() =>
        Motivo(new(LogoDepois, null, null, Antes)).Should().Be(MotivoDaConfirmacaoSemValor.ArquivoRecebidoDepois);

    [Fact]
    public void MotivoDeNaoValer_ConflitoDecididoUmMicrossegundoDepois_NaoVale() =>
        Motivo(new(null, LogoDepois, null, Antes)).Should().Be(MotivoDaConfirmacaoSemValor.ConflitoDecididoDepois);

    [Fact]
    public void MotivoDeNaoValer_EnvioGeradoUmMicrossegundoDepois_NaoVale() =>
        Motivo(new(null, null, LogoDepois, Antes)).Should().Be(MotivoDaConfirmacaoSemValor.EnvioGeradoDepois);

    [Fact]
    public void MotivoDeNaoValer_FimDasInscricoesUmMicrossegundoDepois_InscricoesReabertas() =>
        Motivo(new(null, null, null, LogoDepois)).Should().Be(MotivoDaConfirmacaoSemValor.InscricoesReabertas);

    [Fact]
    public void MotivoDeNaoValer_NovoPeriodoDeInscricoesJaEncerrado_ContinuaSemValer() =>
        Motivo(new(Antes, Antes, Antes, ConfirmadaEm.AddDays(5))).Should().Be(MotivoDaConfirmacaoSemValor.InscricoesReabertas);

    [Theory]
    [InlineData(-30)]
    [InlineData(-1)]
    public void MotivoDeNaoValer_RetificacaoQueNaoReabreAsInscricoes_Vale(int diasAteOFim) =>
        Motivo(new(null, null, null, ConfirmadaEm.AddDays(diasAteOFim))).Should().BeNull();

    [Theory]
    [InlineData(true, true, true, MotivoDaConfirmacaoSemValor.ArquivoRecebidoDepois)]
    [InlineData(false, true, true, MotivoDaConfirmacaoSemValor.ConflitoDecididoDepois)]
    [InlineData(false, false, true, MotivoDaConfirmacaoSemValor.EnvioGeradoDepois)]
    [InlineData(false, false, false, MotivoDaConfirmacaoSemValor.InscricoesReabertas)]
    public void MotivoDeNaoValer_MaisDeUmMotivo_DizOPrimeiroDaOrdem(
        bool arquivo, bool conflito, bool envio, MotivoDaConfirmacaoSemValor esperado)
    {
        DadosAtuaisDaImportacaoDasNotas atuais = new(
            arquivo ? LogoDepois : null, conflito ? LogoDepois : null, envio ? LogoDepois : null, LogoDepois);

        Motivo(atuais).Should().Be(esperado);
    }

    [Fact]
    public void MotivoDaConfirmacaoSemValor_Valores_CodigosPublicados() =>
        Enum.GetValues<MotivoDaConfirmacaoSemValor>().ToDictionary(static v => v, static v => v.Codigo())
            .Should().Equal(new Dictionary<MotivoDaConfirmacaoSemValor, string>
            {
                [MotivoDaConfirmacaoSemValor.ArquivoRecebidoDepois] = "ARQUIVO_RECEBIDO_DEPOIS",
                [MotivoDaConfirmacaoSemValor.ConflitoDecididoDepois] = "CONFLITO_DECIDIDO_DEPOIS",
                [MotivoDaConfirmacaoSemValor.EnvioGeradoDepois] = "ENVIO_GERADO_DEPOIS",
                [MotivoDaConfirmacaoSemValor.InscricoesReabertas] = "INSCRICOES_REABERTAS",
            });

    private static MotivoDaConfirmacaoSemValor? Motivo(DadosAtuaisDaImportacaoDasNotas atuais) =>
        ValidadeDaConfirmacaoDasNotas.MotivoDeNaoValer(Confirmacao, atuais);
}
