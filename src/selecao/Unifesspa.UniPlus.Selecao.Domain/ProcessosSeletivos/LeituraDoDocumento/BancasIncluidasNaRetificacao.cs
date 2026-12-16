namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Bancas incluídas por chave da fase ou da etapa, com suas posições e recusas no documento.</summary>
public sealed record BancasIncluidasLidas(
    IReadOnlyDictionary<string, IReadOnlyList<(BancaRequerida Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> DasFases,
    IReadOnlyDictionary<string, IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> DasEtapas,
    OrigemNoDocumento Origem)
{
    internal ConferenciasDasBancasPorChave ConferenciasDasFases => new(DasFases.Values.SelectMany(static bancas => bancas.Select(static banca => banca.Conferencia)));

    internal ConferenciasDasBancasPorChave ConferenciasDasEtapas => new(DasEtapas.Values.SelectMany(static bancas => bancas.Select(static banca => banca.Conferencia)));
}

/// <summary>Lê as bancas acrescentadas a fases e etapas que já pertencem ao processo.</summary>
public static class BancasIncluidasNaRetificacao
{
    public static BancasIncluidasLidas Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        ArgumentNullException.ThrowIfNull(configuracao);
        PartesNovasDaRetificacao novas = PartesNovasDaRetificacao.De(declaracoes, configuracao);
        Dictionary<string, IReadOnlyList<(BancaRequerida, int, ConferenciaDaBancaDeclarada)>> fases = new(StringComparer.Ordinal);
        Dictionary<string, IReadOnlyList<(BancaDaEtapa, int, ConferenciaDaBancaDeclarada)>> etapas = new(StringComparer.Ordinal);
        List<ParteRecusada> recusas = [];
        LerFases(novas.FasesComBancasNovas, cadastros, configuracao, fases, recusas);
        LerEtapas(novas.EtapasComBancasNovas, cadastros, configuracao, etapas, recusas);
        return new(fases, etapas, OrigemNoDocumento.SoComPartesRecusadas(recusas));
    }

    /// <summary>Reúne as recusas e as posições das bancas na configuração resultante.</summary>
    internal static OrigemNoDocumento OrigemDasBancas(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao, BancasIncluidasLidas incluidas)
    {
        Dictionary<string, IReadOnlyList<int>> listas = new(StringComparer.Ordinal);
        PosicoesDasFases(documento, configuracao, incluidas, listas);
        PosicoesDasEtapas(documento, configuracao, incluidas, listas);
        return OrigemNoDocumento.Reunir([OrigemNoDocumento.DasPosicoes(listas), OrigemNoDocumento.SoComPartesRecusadas(incluidas.Origem.PartesRecusadas)]);
    }

    private static void PosicoesDasFases(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao, BancasIncluidasLidas incluidas, Dictionary<string, IReadOnlyList<int>> listas)
    {
        for (int i = 0; i < configuracao.Cronograma.CronogramaFases.Count; i++)
        {
            FaseCronograma fase = configuracao.Cronograma.CronogramaFases[i];
            if (incluidas.DasFases.ContainsKey(fase.Chave.Valor))
                listas.Add($"fases[{i}].bancasRequeridas", Posicoes(fase.BancasRequeridas.Select(b => b.Chave.Valor), documento.Fases.First(f => f.Chave == fase.Chave.Valor).Bancas));
        }
    }

    private static void PosicoesDasEtapas(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao, BancasIncluidasLidas incluidas, Dictionary<string, IReadOnlyList<int>> listas)
    {
        for (int i = 0; i < configuracao.Avaliacao.Etapas.Count; i++)
        {
            EtapaProcesso etapa = configuracao.Avaliacao.Etapas[i];
            if (incluidas.DasEtapas.ContainsKey(etapa.Chave.Valor))
                listas.Add($"etapas[{i}].bancas", Posicoes(etapa.Bancas.Select(b => b.Chave.Valor), documento.Etapas.First(e => e.Chave == etapa.Chave.Valor).Bancas));
        }
    }

    private static int[] Posicoes(IEnumerable<string> chaves, IReadOnlyList<BancaNoDocumento> bancas)
    {
        int ausentes = 0;
        return [.. chaves.Select(chave => bancas.FirstOrDefault(banca => banca.Chave == chave)?.PosicaoNoDocumento ?? bancas.Count + ausentes++)];
    }

    private static void LerFases(IReadOnlyList<FaseNoDocumento> fases, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao,
        Dictionary<string, IReadOnlyList<(BancaRequerida, int, ConferenciaDaBancaDeclarada)>> lidas, List<ParteRecusada> recusas)
    {
        foreach (FaseNoDocumento fase in fases)
        {
            ValorLido<IReadOnlyList<(BancaRequerida Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> leitura = LeituraDasBancasDaFase.Ler(fase.Bancas, cadastros);
            lidas.Add(fase.Chave, leitura.Valor);
            int posicao = configuracao.Cronograma.CronogramaFases.ToList().FindIndex(f => f.Chave.Valor == fase.Chave);
            recusas.AddRange(Recusas(leitura.Recusas, "fases", posicao, fase.PosicaoNoDocumento));
        }
    }

    private static void LerEtapas(IReadOnlyList<EtapaNoDocumento> etapas, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao,
        Dictionary<string, IReadOnlyList<(BancaDaEtapa, int, ConferenciaDaBancaDeclarada)>> lidas, List<ParteRecusada> recusas)
    {
        foreach (EtapaNoDocumento etapa in etapas)
        {
            int posicao = configuracao.Avaliacao.Etapas.ToList().FindIndex(e => e.Chave.Valor == etapa.Chave);
            EtapaProcesso existente = configuracao.Avaliacao.Etapas[posicao];
            ValorLido<IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> leitura = LeituraDasBancasDaEtapa.Ler(etapa.Bancas, cadastros, CaraterAceito(existente));
            lidas.Add(etapa.Chave, leitura.Valor);
            recusas.AddRange(Recusas(leitura.Recusas, "etapas", posicao, etapa.PosicaoNoDocumento));
        }
    }

    private static CaraterEtapa? CaraterAceito(EtapaProcesso etapa) =>
        Enum.IsDefined(etapa.Carater) && CaraterDaEtapa.ValidarAdmitido(etapa.Carater, etapa.TipoEtapa.AdmitePontuacao,
            etapa.TipoEtapa.AdmiteEliminacao, etapa.TipoEtapa.Nome, etapa.TipoEtapa.AdmiteConferencia).Count == 0
            ? etapa.Carater : null;

    internal static IEnumerable<ParteRecusada> Recusas(IReadOnlyList<RecusaDaParte> recusas, string lista, int posicao, int posicaoNoDocumento) =>
        recusas.Select(recusa => new ParteRecusada(
            $"{lista}[{posicao}].{recusa.Parte}", recusa.Chave, recusa.PosicaoNoDocumento,
            new FieldError(PonteiroNoDocumento.Converter($"{lista}[{posicaoNoDocumento}].{recusa.Campo}", OrigemNoDocumento.Identidade), recusa.Erro)));
}
