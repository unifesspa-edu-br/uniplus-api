namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Regras lidas das bancas mantidas, por chave da fase ou etapa.</summary>
public sealed record BancasMantidasLidas(
    IReadOnlyDictionary<string, IReadOnlyList<RegraLidaDaBanca>> DasFases,
    IReadOnlyDictionary<string, IReadOnlyList<RegraLidaDaBanca>> DasEtapas,
    OrigemNoDocumento Origem);

/// <summary>A regra declarada para uma banca mantida.</summary>
public sealed record RegraLidaDaBanca(ChaveLocal Banca, RegraDeDeliberacao? Regra);

/// <summary>Lê as regras alteradas das bancas que já pertencem ao processo.</summary>
public static class BancasMantidasNaRetificacao
{
    public static BancasMantidasLidas Ler(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, AlteracoesDoDocumento alteracoes)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(alteracoes);
        MudancaDaBancaMantida[] mudancas = [.. alteracoes.Itens.Select(MudancaDaBancaMantida.De).OfType<MudancaDaBancaMantida>()];
        Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> fases = new(StringComparer.Ordinal);
        Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> etapas = new(StringComparer.Ordinal);
        List<ParteRecusada> recusas = [];
        LerFases(declaracoes, configuracao, mudancas, fases, recusas);
        LerEtapas(declaracoes, configuracao, mudancas, etapas, recusas);
        return new(fases, etapas, OrigemNoDocumento.SoComPartesRecusadas(recusas));
    }

    private static void LerFases(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, MudancaDaBancaMantida[] mudancas,
        Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> lidas, List<ParteRecusada> recusas)
    {
        foreach (FaseNoDocumento fase in declaracoes.Fases)
        {
            int posicao = configuracao.Cronograma.CronogramaFases.ToList().FindIndex(f => f.Chave.Valor == fase.Chave);
            if (posicao < 0) continue;
            IEnumerable<string> existentes = configuracao.Cronograma.CronogramaFases[posicao].BancasRequeridas.Select(b => b.Chave.Valor);
            LerBancas(fase.Bancas, ChavesAlteradas(mudancas, false, fase.Chave, existentes), ("fases", posicao, fase.PosicaoNoDocumento), fase.Chave, lidas, recusas);
        }
    }

    private static void LerEtapas(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, MudancaDaBancaMantida[] mudancas,
        Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> lidas, List<ParteRecusada> recusas)
    {
        foreach (EtapaNoDocumento etapa in declaracoes.Etapas)
        {
            int posicao = configuracao.Avaliacao.Etapas.ToList().FindIndex(e => e.Chave.Valor == etapa.Chave);
            if (posicao < 0) continue;
            IEnumerable<string> existentes = configuracao.Avaliacao.Etapas[posicao].Bancas.Select(b => b.Chave.Valor);
            LerBancas(etapa.Bancas, ChavesAlteradas(mudancas, true, etapa.Chave, existentes), ("etapas", posicao, etapa.PosicaoNoDocumento), etapa.Chave, lidas, recusas);
        }
    }

    private static HashSet<string> ChavesAlteradas(MudancaDaBancaMantida[] mudancas, bool naEtapa, string lugar, IEnumerable<string> existentes) =>
        mudancas.Where(m => m.NaEtapa == naEtapa && m.ChaveDoLugar == lugar).Select(m => m.ChaveDaBanca)
            .Intersect(existentes, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);

    private static void LerBancas(IReadOnlyList<BancaNoDocumento> bancas, HashSet<string> chaves, (string Lista, int Posicao, int PosicaoNoDocumento) lugar,
        string chaveDoLugar, Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> lidas, List<ParteRecusada> recusas)
    {
        List<RegraLidaDaBanca> regras = [];
        string lista = lugar.Lista == "fases" ? "bancasRequeridas" : "bancas";
        foreach (BancaNoDocumento banca in bancas.Where(b => chaves.Contains(b.Chave)))
        {
            (RegraDeDeliberacao? regra, RecusaDaParte[] recusasDaRegra) = DeclaracoesDaBancaLidas.LerRegra(banca, lista);
            recusas.AddRange(BancasIncluidasNaRetificacao.Recusas(recusasDaRegra, lugar.Lista, lugar.Posicao, lugar.PosicaoNoDocumento));
            if (recusasDaRegra.Length == 0) regras.Add(new(ChaveLocal.Criar(banca.Chave).Value, regra));
        }
        if (regras.Count > 0 || bancas.Any(b => chaves.Contains(b.Chave))) lidas.Add(chaveDoLugar, regras);
    }
}
