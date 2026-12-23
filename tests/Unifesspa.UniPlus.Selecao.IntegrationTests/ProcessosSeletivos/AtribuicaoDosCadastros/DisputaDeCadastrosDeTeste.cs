namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

/// <summary>
/// Duas operações em transações próprias: a segunda começa com a primeira ainda aberta, fica comprovadamente à espera dela e só termina
/// depois que a primeira confirma.
/// </summary>
internal static class DisputaDeCadastrosDeTeste
{
    internal static async Task<T> DisputarAsync<T>(ProcessoSeletivoDbFixture fixture, Func<TransacaoQueRetemBloqueios, Task> primeira,
        Func<TransacaoQueRetemBloqueios, Task<T>> segunda)
    {
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await primeira(retida);
        Task<T> emEspera = segunda(espera);
        await AguardarBloqueioAsync(fixture.ConnectionString, espera.Contexto, pidBloqueador: PidDoBackend(retida.Contexto));
        await retida.ConfirmarAsync();
        T resultado = await emEspera.WaitAsync(EsperaMaxima);
        await espera.ConfirmarAsync();
        return resultado;
    }
}
