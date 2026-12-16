namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As fases e etapas cujas chaves ainda não pertencem ao processo.</summary>
public sealed record PartesNovasDaRetificacao(IReadOnlyList<FaseNoDocumento> Fases, IReadOnlyList<EtapaNoDocumento> Etapas)
{
    public IReadOnlyList<FormularioNoDocumento> FormulariosNovos { get; init; } = [];

    public IReadOnlyList<FaseNoDocumento> FasesComBancasNovas { get; init; } = [];

    public IReadOnlyList<EtapaNoDocumento> EtapasComBancasNovas { get; init; } = [];

    public static PartesNovasDaRetificacao De(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        HashSet<string> fases = configuracao.Cronograma.CronogramaFases.Select(f => f.Chave.Valor).ToHashSet(StringComparer.Ordinal);
        HashSet<string> etapas = configuracao.Avaliacao.Etapas.Select(e => e.Chave.Valor).ToHashSet(StringComparer.Ordinal);
        return new([.. declaracoes.Fases.Where(f => !fases.Contains(f.Chave))],
            [.. declaracoes.Etapas.Where(e => !etapas.Contains(e.Chave))])
        {
            FormulariosNovos = [.. declaracoes.Formularios.Where(f => !configuracao.Coleta.Formularios.Any(existente => existente.Codigo.Valor == f.Codigo))],
            FasesComBancasNovas = [.. declaracoes.Fases.Where(f => fases.Contains(f.Chave)).Select(f => f with
            { Bancas = [.. f.Bancas.Where(b => !configuracao.Cronograma.CronogramaFases.First(existente => existente.Chave.Valor == f.Chave).BancasRequeridas.Any(existente => existente.Chave.Valor == b.Chave))] })],
            EtapasComBancasNovas = [.. declaracoes.Etapas.Where(e => etapas.Contains(e.Chave)).Select(e => e with
            { Bancas = [.. e.Bancas.Where(b => !configuracao.Avaliacao.Etapas.First(existente => existente.Chave.Valor == e.Chave).Bancas.Any(existente => existente.Chave.Valor == b.Chave))] })],
        };
    }
}
