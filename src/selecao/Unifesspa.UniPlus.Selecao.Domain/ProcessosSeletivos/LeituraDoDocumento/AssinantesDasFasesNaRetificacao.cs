namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record AssinantesLidosDaFase(string ChaveDaFase, IReadOnlyList<string>? Codigos);

internal sealed record AssinantesDasFasesLidos(IReadOnlyList<AssinantesLidosDaFase> Itens);

internal static class AssinantesDasFasesNaRetificacao
{
    internal static AssinantesDasFasesLidos Ler(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, AlteracoesDoDocumento alteracoes)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(alteracoes);
        return new([.. alteracoes.Itens.Select(MudancaNosAssinantesDaFase.De)
            .Where(static mudanca => mudanca is not null).Select(static mudanca => mudanca!.ChaveDaFase).Distinct()
            .Where(chave => configuracao.Cronograma.CronogramaFases.SingleOrDefault(fase => fase.Chave.Valor == chave) is not null)
            .Select(chave => LerFase(chave, declaracoes))]);
    }

    private static AssinantesLidosDaFase LerFase(string chave, DeclaracoesDoDocumento declaracoes)
    {
        IReadOnlyList<string>? codigos = declaracoes.Fases.SingleOrDefault(fase => fase.Chave == chave)?.Assinantes;
        return new(chave, codigos is { Count: > 0 } ? codigos : null);
    }
}
