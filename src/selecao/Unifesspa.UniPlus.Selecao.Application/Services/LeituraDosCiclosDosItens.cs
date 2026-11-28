namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Lê os atos do processo e as declarações de novo resultado das versões publicadas e monta o ciclo de cada item. A
/// consulta dos itens previstos e a publicação do item leem por aqui, para responderem o mesmo.
/// </summary>
/// <remarks>
/// A leitura falha quando as declarações das versões não podem ser lidas: nunca se responde "nenhum ciclo novo" por não
/// ter conseguido ler.
/// </remarks>
public sealed class LeituraDosCiclosDosItens(IAtoDoProcessoRepository atos, DeclaracoesDeCicloNovoDasVersoes versoes)
{
    internal async Task<Result<CiclosDosItensDoEdital>> LerAsync(Guid processoSeletivoId, int numeroDaVersaoVigente, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<DeclaracaoLidaDaVersao>> lidas = await versoes.LerAsync(processoSeletivoId, numeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure)
        {
            return Result<CiclosDosItensDoEdital>.Failure(lidas.Error!);
        }

        // As versões são lidas antes dos atos: uma retificação que confirma entre as duas leituras tem o ato na lista de atos.
        IReadOnlyList<AtoDoProcesso> doProcesso = await atos.ListarDoProcessoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);

        return Ciclos(doProcesso, DeclaracoesDeCicloNovoDasVersoes.Ligar(lidas.Value!, doProcesso));
    }

    private static Result<CiclosDosItensDoEdital> Ciclos(IReadOnlyList<AtoDoProcesso> doProcesso, Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>> declaracoes) =>
        declaracoes.IsFailure
            ? Result<CiclosDosItensDoEdital>.Failure(declaracoes.Error!)
            : Result<CiclosDosItensDoEdital>.Success(new(CadeiasDosProdutosPrevistos.De(doProcesso), declaracoes.Value!));
}
