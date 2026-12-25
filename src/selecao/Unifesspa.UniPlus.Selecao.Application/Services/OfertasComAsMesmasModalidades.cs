namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As modalidades das opções de curso de uma inscrição na versão que ela fixou. Cada conjunto de modalidades é identificado
/// pela primeira oferta da versão que o tem, e por isso só se compara com os da mesma versão.
/// </summary>
/// <param name="DaPrimeira">Nulo sem 1ª opção que a versão conheça, caso em que valem as modalidades de todas as ofertas.</param>
/// <param name="DaSegunda">Nulo sem 2ª opção que a versão admita.</param>
internal readonly record struct ModalidadesDasOpcoes(Guid? DaPrimeira, Guid? DaSegunda);

/// <summary>
/// Diz quais inscrições de uma versão têm as mesmas modalidades nas opções de curso. O contexto da versão só depende das
/// opções por essas modalidades, então o de uma delas (<see cref="ContextoDaVersaoFixadaResolver.ParaAsOpcoes"/>) vale para as
/// demais.
/// </summary>
internal sealed class OfertasComAsMesmasModalidades
{
    private readonly RespostasAdmitidas _admitidas;
    private readonly Dictionary<Guid, Guid> _primeiraComAsMesmas;

    internal OfertasComAsMesmasModalidades(ConfiguracaoPublicada configuracao)
    {
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas = configuracao.Vagas.DistribuicaoVagas;
        _admitidas = ContextoDaVersaoFixadaResolver.Admitidas(configuracao);
        _primeiraComAsMesmas = ofertas.ToDictionary(static oferta => oferta.OfertaCursoOrigemId,
            oferta => ofertas.First(outra => DerivacoesDaOferta.TemAsMesmasModalidades(outra, oferta)).OfertaCursoOrigemId);
    }

    /// <remarks>
    /// Duas opções com as mesmas modalidades continuam sendo duas: sem a 2ª opção, a modalidade dela não é informada.
    /// </remarks>
    internal ModalidadesDasOpcoes ModalidadesDe(InscricaoNaVersaoFixada inscricao)
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao
            .Reidratar(inscricao.OfertaCursoId, inscricao.OfertaCursoSegundaOpcaoId).AdmitidasNaVersao(_admitidas);
        return new(PrimeiraComAsMesmas(opcoes.Primeira), PrimeiraComAsMesmas(opcoes.Segunda));
    }

    private Guid? PrimeiraComAsMesmas(Guid? oferta) => oferta is { } escolhida ? _primeiraComAsMesmas[escolhida] : null;
}
