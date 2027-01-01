namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// Quem assinava uma fase na versão publicada e quem assina no arquivo da retificação, na ordem das diferenças do
/// documento. Serve ao aviso de fase sem assinantes e à exibição dos nomes; nada é decidido por ela.
/// </summary>
/// <param name="ChaveDaFase">A chave da fase no documento.</param>
/// <param name="NomeDaFase">O nome do tipo da fase; nulo quando a fase não pôde ser lida.</param>
/// <param name="Antes">Os códigos dos assinantes da versão publicada, na ordem.</param>
/// <param name="Agora">Os códigos dos assinantes do arquivo, na ordem; vazia quando a lista é omitida ou vazia.</param>
internal sealed record AssinantesAntesEDepois(string ChaveDaFase, string? NomeDaFase, IReadOnlyList<string> Antes, IReadOnlyList<string> Agora)
{
    internal static IReadOnlyList<AssinantesAntesEDepois> Das(
        AlteracoesDoDocumento alteracoes, DeclaracoesDoDocumento declaracoes,
        IReadOnlyCollection<FaseCronograma> fasesDaBase, IReadOnlyCollection<FaseCronograma> fasesAtuais)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(declaracoes);
        return [.. ChavesAfetadas(alteracoes).Select(chave => Montar(chave, declaracoes, fasesDaBase, fasesAtuais))];
    }

    private static IEnumerable<string> ChavesAfetadas(AlteracoesDoDocumento alteracoes) =>
        alteracoes.Itens.Select(ChaveDa).Where(static chave => chave is not null).Select(static chave => chave!).Distinct(StringComparer.Ordinal);

    private static string? ChaveDa(AlteracoesDoDocumento.Alteracao item) =>
        MudancaNosAssinantesDaFase.De(item) is { } mudanca ? mudanca.ChaveDaFase
        : item.Bloco == AlteracoesDoDocumento.BlocoDasFases && AlteracoesAceitasNaRetificacao.ParteIncluida(item) ? item.Chave
        : null;

    private static AssinantesAntesEDepois Montar(
        string chave, DeclaracoesDoDocumento declaracoes,
        IReadOnlyCollection<FaseCronograma> fasesDaBase, IReadOnlyCollection<FaseCronograma> fasesAtuais)
    {
        FaseCronograma? daBase = FaseDa(chave, fasesDaBase);
        string? nome = daBase?.TipoFaseNome ?? FaseDa(chave, fasesAtuais)?.TipoFaseNome;
        return new(chave, nome, CodigosDaFase(daBase), CodigosDaDeclaracao(chave, declaracoes));
    }

    private static FaseCronograma? FaseDa(string chave, IReadOnlyCollection<FaseCronograma> fases) =>
        fases.FirstOrDefault(fase => fase.Chave.Valor == chave);

    private static IReadOnlyList<string> CodigosDaFase(FaseCronograma? fase) => fase?.Assinantes?.Codigos ?? [];

    private static IReadOnlyList<string> CodigosDaDeclaracao(string chave, DeclaracoesDoDocumento declaracoes) =>
        declaracoes.Fases.FirstOrDefault(fase => fase.Chave == chave)?.Assinantes ?? [];
}
