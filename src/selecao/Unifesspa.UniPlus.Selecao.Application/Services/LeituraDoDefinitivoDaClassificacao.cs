namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Responde qual ato e qual cálculo valem hoje como resultado definitivo da classificação do processo (ADR-0196).</summary>
/// <remarks>
/// O item é o que a versão vigente do edital declara como definitivo, na fase ou na etapa que decide a classificação. A versão que não
/// declara nenhum não tem resultado definitivo a publicar. A leitura não trava o processo: quem grava com base na resposta trava antes
/// de chamar.
/// </remarks>
public sealed class LeituraDoDefinitivoDaClassificacao(
    ConfiguracaoVigenteDoProcesso configuracoes, LeituraDoResultadoPublicado resultados, TimeProvider relogio)
{
    /// <exception cref="InvalidOperationException">
    /// A configuração ou os ciclos dos itens não puderam ser lidos, ou o edital declara mais de um definitivo da classificação.
    /// </exception>
    internal async Task<ResultadoPublicadoDoItem> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        ConfiguracaoVigente vigente = LidaOuFalha(await configuracoes
            .LerAsync(processoSeletivoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false));

        return UnicoDefinitivo(processoSeletivoId, vigente) is { } item
            ? LidaOuFalha(await resultados
                .LerAsync(processoSeletivoId, item, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false))
            : new ResultadoPublicadoDoItem.NaoPublicado();
    }

    private static IdentidadeDoItemDoEdital? UnicoDefinitivo(Guid processoSeletivoId, ConfiguracaoVigente vigente) =>
        ProjecaoDosProdutosPrevistos.DefinitivosDaClassificacao(vigente.Configuracao) switch
        {
            [] => null,
            [var item] => item,
            { Count: var quantidade } => throw new InvalidOperationException(
                $"A versão {vigente.NumeroDaVersao} do edital do processo {processoSeletivoId} declara {quantidade} resultados definitivos da classificação, e a chamada parte de um só."),
        };

    private static T LidaOuFalha<T>(Result<T> leitura) => leitura.IsSuccess
        ? leitura.Value!
        : throw new InvalidOperationException($"O resultado definitivo da classificação não pôde ser lido ({leitura.Error!.Code}).");
}
