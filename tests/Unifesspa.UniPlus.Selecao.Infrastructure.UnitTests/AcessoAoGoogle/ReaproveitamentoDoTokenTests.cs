namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using System.Net;
using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;

public sealed class ReaproveitamentoDoTokenTests
{
    [Fact]
    public async Task TokenLongeDeVencer_EReaproveitadoSemNovaChamada()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        await cenario.ObterTokenAsync();
        cenario.Relogio.Advance(TimeSpan.FromSeconds(3600 - 61));

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Value.Should().Be(GoogleFalso.TokenDeAcesso);
        cenario.Google.Chamadas.Should().HaveCount(3);
    }

    [Fact]
    public async Task TokenPertoDeVencer_ETrocadoPorOutroComOsTresPassos()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        await cenario.ObterTokenAsync();
        cenario.Relogio.Advance(TimeSpan.FromSeconds(3600 - 60));

        Result<string> resultado = await cenario.ObterTokenAsync();

        resultado.Value.Should().Be($"{GoogleFalso.TokenDeAcesso}-2");
        cenario.Google.Chamadas.Should().HaveCount(6);
    }

    [Fact]
    public async Task ArquivoDoTokenDoPod_ELidoDeNovoACadaTroca()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        await cenario.ObterTokenAsync();
        await File.WriteAllTextAsync(cenario.ArquivoDoToken, "token-do-pod-renovado");
        cenario.Relogio.Advance(TimeSpan.FromHours(1));

        await cenario.ObterTokenAsync();

        cenario.Google.Chamadas[3].Corpo.Should().Contain("subject_token=token-do-pod-renovado");
    }

    [Fact]
    public async Task EscoposDiferentes_TemTokensDiferentesEOMesmoConjuntoReaproveita()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        Result<string> agenda = await cenario.ObterTokenAsync("agenda", "sala");

        Result<string> arquivos = await cenario.ObterTokenAsync("arquivos");
        Result<string> repetido = await cenario.ObterTokenAsync("sala", "agenda", "sala");

        arquivos.Value.Should().NotBe(agenda.Value);
        repetido.Value.Should().Be(agenda.Value);
        cenario.Google.Chamadas.Should().HaveCount(6);
    }

    [Fact]
    public async Task PedidosAoMesmoTempo_FazemUmaTrocaSo()
    {
        using CenarioDoAcessoAoGoogle cenario = new();
        TaskCompletionSource<HttpResponseMessage> troca = new(TaskCreationOptions.RunContinuationsAsynchronously);
        cenario.Google.Responder(GoogleFalso.TrocaDoTokenDoPod, () => troca.Task);
        Task<Result<string>>[] pedidos = [cenario.ObterTokenAsync(), cenario.ObterTokenAsync()];

        troca.SetResult(TokenFederado());
        Result<string>[] resultados = await Task.WhenAll(pedidos);

        resultados.Should().OnlyContain(static resultado => resultado.Value == GoogleFalso.TokenDeAcesso);
        cenario.Google.Chamadas.Should().HaveCount(3);
    }

    [Fact]
    public async Task SemEscopo_ErroDeQuemChama()
    {
        using CenarioDoAcessoAoGoogle cenario = new();

        Func<Task> pedir = () => cenario.Provedores.PedirSemEscopoAsync();

        await pedir.Should().ThrowAsync<ArgumentException>();
        cenario.Google.Chamadas.Should().BeEmpty();
    }

    private static HttpResponseMessage TokenFederado() => new(HttpStatusCode.OK)
    {
        Content = new StringContent(
            $$"""{"access_token":"{{GoogleFalso.TokenFederado}}","expires_in":3600}""", Encoding.UTF8, "application/json"),
    };
}
