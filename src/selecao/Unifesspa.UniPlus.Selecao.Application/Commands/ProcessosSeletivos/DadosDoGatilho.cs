namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Services;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O catálogo de dados do candidato na forma que a conferência dos gatilhos das exigências usa: o
/// vocabulário fechado, estendido pelos dados categóricos de escopo-processo, o universo de dados que o
/// processo resolve, o domínio dinâmico da oferta do próprio processo e a fase em que cada dado é conhecido.
/// </summary>
internal sealed record DadosDoGatilho(
    IReadOnlyDictionary<string, DescritorDadoCandidato> Vocabulario,
    IReadOnlyDictionary<string, string> PontoResolucaoPorDado,
    IReadOnlyDictionary<string, string> MembroPorAgregado,
    IReadOnlySet<string> Resolviveis,
    IReadOnlyDictionary<string, DominioDeValores> DominiosDinamicos,
    IReadOnlyDictionary<string, DadoCandidatoView> Catalogo)
{
    /// <summary>Lê o catálogo de dados, a única consulta cross-módulo da conferência dos gatilhos.</summary>
    public static async Task<DadosDoGatilho> LerAsync(
        ProcessoSeletivo processo, IDadoCandidatoReader dadoCandidatoReader, IModalidadeReader modalidadeReader, CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidatoView> catalogo = await dadoCandidatoReader
            .ListarAsync(cancellationToken)
            .ConfigureAwait(false);
        return new DadosDoGatilho(
            VocabularioFechado(catalogo),
            VocabularioDeDados.PontoResolucaoPorDado(catalogo),
            VocabularioDeDados.MembroPorAgregado(catalogo),
            VocabularioDeDados.QueOProcessoResolve(processo, catalogo),
            VocabularioDeDados.DominiosDinamicos(processo, catalogo, await DescricoesDasModalidades.LerAsync(modalidadeReader, cancellationToken).ConfigureAwait(false)),
            catalogo.ToDictionary(static f => f.Codigo, StringComparer.Ordinal));
    }

    private static Dictionary<string, DescritorDadoCandidato> VocabularioFechado(IReadOnlyList<DadoCandidatoView> catalogo)
    {
        Dictionary<string, DescritorDadoCandidato> vocabulario = [];
        foreach (DadoCandidatoView dado in catalogo)
        {
            AcrescentarDescritor(vocabulario, dado);
        }

        return vocabulario;
    }

    private static void AcrescentarDescritor(Dictionary<string, DescritorDadoCandidato> vocabulario, DadoCandidatoView dado)
    {
        if (VocabularioDeDados.Classificar(dado) is { } tipo &&
            DescritorDadoCandidato.Criar(dado.Codigo, tipo, dado.ValoresDominio) is { IsSuccess: true } descritor)
        {
            vocabulario[dado.Codigo] = descritor.Value!;
        }
    }
}
