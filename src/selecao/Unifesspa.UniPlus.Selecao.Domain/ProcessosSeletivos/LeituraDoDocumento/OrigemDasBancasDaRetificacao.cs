namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne as origens das bancas incluídas e mantidas na retificação.</summary>
public static class OrigemDasBancasDaRetificacao
{
    /// <summary>Reúne as recusas e as posições das bancas na configuração resultante.</summary>
    public static OrigemNoDocumento Das(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao, BancasIncluidasLidas? incluidas, BancasMantidasLidas? mantidas)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(configuracao);
        Dictionary<string, IReadOnlyList<int>> listas = new(StringComparer.Ordinal);
        PosicoesDasFases(documento, configuracao, incluidas, mantidas, listas);
        PosicoesDasEtapas(documento, configuracao, incluidas, mantidas, listas);
        return OrigemNoDocumento.Reunir([OrigemNoDocumento.DasPosicoes(listas), incluidas?.Origem ?? OrigemNoDocumento.Identidade, mantidas?.Origem ?? OrigemNoDocumento.Identidade]);
    }

    private static void PosicoesDasFases(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao, BancasIncluidasLidas? incluidas, BancasMantidasLidas? mantidas, Dictionary<string, IReadOnlyList<int>> listas)
    {
        for (int i = 0; i < configuracao.Cronograma.CronogramaFases.Count; i++)
        {
            FaseCronograma fase = configuracao.Cronograma.CronogramaFases[i];
            if (incluidas?.DasFases.ContainsKey(fase.Chave.Valor) == true || mantidas?.DasFases.ContainsKey(fase.Chave.Valor) == true)
                listas.Add($"fases[{i}].bancasRequeridas", Posicoes(fase.BancasRequeridas.Select(b => b.Chave.Valor), documento.Fases.First(f => f.Chave == fase.Chave.Valor).Bancas));
        }
    }

    private static void PosicoesDasEtapas(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao, BancasIncluidasLidas? incluidas, BancasMantidasLidas? mantidas, Dictionary<string, IReadOnlyList<int>> listas)
    {
        for (int i = 0; i < configuracao.Avaliacao.Etapas.Count; i++)
        {
            EtapaProcesso etapa = configuracao.Avaliacao.Etapas[i];
            if (incluidas?.DasEtapas.ContainsKey(etapa.Chave.Valor) == true || mantidas?.DasEtapas.ContainsKey(etapa.Chave.Valor) == true)
                listas.Add($"etapas[{i}].bancas", Posicoes(etapa.Bancas.Select(b => b.Chave.Valor), documento.Etapas.First(e => e.Chave == etapa.Chave.Valor).Bancas));
        }
    }

    private static int[] Posicoes(IEnumerable<string> chaves, IReadOnlyList<BancaNoDocumento> bancas)
    {
        int ausentes = 0;
        return [.. chaves.Select(chave => bancas.FirstOrDefault(banca => banca.Chave == chave)?.PosicaoNoDocumento ?? bancas.Count + ausentes++)];
    }
}
