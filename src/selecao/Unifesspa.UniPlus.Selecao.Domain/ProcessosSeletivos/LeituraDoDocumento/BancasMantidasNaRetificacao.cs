namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Regras, itens, modalidades e impedimentos lidos das bancas mantidas, por chave da fase ou etapa.</summary>
public sealed record BancasMantidasLidas(
    IReadOnlyDictionary<string, IReadOnlyList<RegraLidaDaBanca>> DasFases,
    IReadOnlyDictionary<string, IReadOnlyList<RegraLidaDaBanca>> DasEtapas,
    OrigemNoDocumento Origem)
{
    public IReadOnlyList<ItensLidosDaBanca> Itens { get; init; } = [];

    public IReadOnlyList<ModalidadesLidasDaBanca> Modalidades { get; init; } = [];

    public IReadOnlyList<ImpedimentoLidoDaBanca> Impedimentos { get; init; } = [];

    internal ConferenciasDasBancasPorChave ConferenciasDasBancas(IEnumerable<IdentidadeDaBanca> existentes)
    {
        ConferenciasDasBancasPorChave dosItens = new(
            from lida in Itens
            join existente in existentes on lida.Banca equals existente.Chave
            select existente.ComoDeclarada() with { Itens = lida.Itens });
        ConferenciasDasBancasPorChave dasModalidades = new(
            from lida in Modalidades
            join existente in existentes on lida.Banca equals existente.Chave
            select (dosItens.Buscar(lida.Banca) ?? existente.ComoDeclarada()) with { Modalidades = lida.Modalidades });
        return dasModalidades.Com(dosItens);
    }

    internal bool ComBancasNaFase(string chave) => DasFases.ContainsKey(chave) || Itens.Any(i => !i.NaEtapa && i.ChaveDoLugar == chave) || Modalidades.Any(m => !m.NaEtapa && m.ChaveDoLugar == chave);

    internal bool ComBancasNaEtapa(string chave) => DasEtapas.ContainsKey(chave) || Itens.Any(i => i.NaEtapa && i.ChaveDoLugar == chave) || Modalidades.Any(m => m.NaEtapa && m.ChaveDoLugar == chave);
}

/// <summary>Os itens declarados para uma banca mantida.</summary>
public sealed record ItensLidosDaBanca(bool NaEtapa, string ChaveDoLugar, ChaveLocal Banca, IReadOnlyList<ItemDeConferencia> Itens);

/// <summary>As modalidades declaradas para uma banca mantida.</summary>
public sealed record ModalidadesLidasDaBanca(bool NaEtapa, string ChaveDoLugar, ChaveLocal Banca, IReadOnlyList<ModalidadeDaConvocacaoCopiada>? Modalidades);

/// <summary>A declaração de impedimento de uma banca mantida.</summary>
public sealed record ImpedimentoLidoDaBanca(bool NaEtapa, string ChaveDoLugar, ChaveLocal Banca, bool? ImpedeQuemAvaliouDeJulgarORecurso);

/// <summary>A regra declarada para uma banca mantida.</summary>
public sealed record RegraLidaDaBanca(ChaveLocal Banca, RegraDeDeliberacao? Regra);

/// <summary>Lê regras, itens e impedimentos alterados das bancas que já pertencem ao processo.</summary>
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
        List<ItensLidosDaBanca> itens = [];
        List<ImpedimentoLidoDaBanca> impedimentos = [];
        LerFases(declaracoes, configuracao, mudancas, fases, recusas, itens, impedimentos);
        LerEtapas(declaracoes, configuracao, mudancas, etapas, recusas, itens, impedimentos);
        return new(fases, etapas, OrigemNoDocumento.SoComPartesRecusadas(recusas)) { Itens = itens, Impedimentos = impedimentos };
    }

    public static BancasMantidasLidas AcrescentarModalidades(BancasMantidasLidas lidas, DeclaracoesDoDocumento declaracoes,
        ConfiguracaoDeclarada configuracao, AlteracoesDoDocumento alteracoes, CadastrosCitadosNoDocumento cadastros)
    {
        ArgumentNullException.ThrowIfNull(lidas);
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        MudancaDaBancaMantida[] mudancas = [.. alteracoes.Itens.Select(MudancaDaBancaMantida.De).OfType<MudancaDaBancaMantida>()];
        List<ModalidadesLidasDaBanca> modalidades = [.. lidas.Modalidades];
        List<ParteRecusada> recusas = [.. lidas.Origem.PartesRecusadas];
        LerModalidadesDasFases(declaracoes, configuracao, mudancas, cadastros, modalidades, recusas);
        LerModalidadesDasEtapas(declaracoes, configuracao, mudancas, cadastros, modalidades, recusas);
        return lidas with { Modalidades = modalidades, Origem = OrigemNoDocumento.SoComPartesRecusadas(recusas) };
    }

    private static void LerModalidadesDasFases(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao,
        MudancaDaBancaMantida[] mudancas, CadastrosCitadosNoDocumento cadastros, List<ModalidadesLidasDaBanca> lidas, List<ParteRecusada> recusas)
    {
        foreach (FaseNoDocumento fase in declaracoes.Fases)
        {
            int posicao = configuracao.Cronograma.CronogramaFases.ToList().FindIndex(item => item.Chave.Valor == fase.Chave);
            if (posicao < 0) continue;
            IEnumerable<string> existentes = configuracao.Cronograma.CronogramaFases[posicao].BancasRequeridas.Select(item => item.Chave.Valor);
            HashSet<string> chaves = ChavesAlteradas(mudancas, false, fase.Chave, existentes, AssuntoDaBancaMantida.ModalidadesDaConvocacao);
            LerModalidades(fase.Bancas, chaves, ("fases", posicao, fase.PosicaoNoDocumento), (false, fase.Chave), cadastros, lidas, recusas);
        }
    }

    private static void LerModalidadesDasEtapas(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao,
        MudancaDaBancaMantida[] mudancas, CadastrosCitadosNoDocumento cadastros, List<ModalidadesLidasDaBanca> lidas, List<ParteRecusada> recusas)
    {
        foreach (EtapaNoDocumento etapa in declaracoes.Etapas)
        {
            int posicao = configuracao.Avaliacao.Etapas.ToList().FindIndex(item => item.Chave.Valor == etapa.Chave);
            if (posicao < 0) continue;
            IEnumerable<string> existentes = configuracao.Avaliacao.Etapas[posicao].Bancas.Select(item => item.Chave.Valor);
            HashSet<string> chaves = ChavesAlteradas(mudancas, true, etapa.Chave, existentes, AssuntoDaBancaMantida.ModalidadesDaConvocacao);
            LerModalidades(etapa.Bancas, chaves, ("etapas", posicao, etapa.PosicaoNoDocumento), (true, etapa.Chave), cadastros, lidas, recusas);
        }
    }

    private static void LerModalidades(IReadOnlyList<BancaNoDocumento> bancas, HashSet<string> chaves, (string Lista, int Posicao, int PosicaoNoDocumento) lugar,
        (bool NaEtapa, string Chave) identificacao, CadastrosCitadosNoDocumento cadastros, List<ModalidadesLidasDaBanca> lidas, List<ParteRecusada> recusas)
    {
        string lista = identificacao.NaEtapa ? "bancas" : "bancasRequeridas";
        foreach (BancaNoDocumento banca in bancas.Where(item => chaves.Contains(item.Chave)))
        {
            ValorLido<IReadOnlyList<ModalidadeDaConvocacaoCopiada>?> leitura = LeituraDasModalidadesDaBanca.Ler(banca, cadastros, lista, ValorCitadoNaRecusa.De(banca.Chave));
            recusas.AddRange(BancasIncluidasNaRetificacao.Recusas(leitura.Recusas, lugar.Lista, lugar.Posicao, lugar.PosicaoNoDocumento));
            if (leitura.Recusas.Count == 0) lidas.Add(new(identificacao.NaEtapa, identificacao.Chave, ChaveLocal.Criar(banca.Chave).Value, leitura.Valor));
        }
    }

    private static void LerFases(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, MudancaDaBancaMantida[] mudancas,
        Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> lidas, List<ParteRecusada> recusas, List<ItensLidosDaBanca> itens, List<ImpedimentoLidoDaBanca> impedimentos)
    {
        foreach (FaseNoDocumento fase in declaracoes.Fases)
        {
            int posicao = configuracao.Cronograma.CronogramaFases.ToList().FindIndex(f => f.Chave.Valor == fase.Chave);
            if (posicao < 0) continue;
            IEnumerable<string> existentes = configuracao.Cronograma.CronogramaFases[posicao].BancasRequeridas.Select(b => b.Chave.Valor);
            (string Lista, int Posicao, int PosicaoNoDocumento) lugar = ("fases", posicao, fase.PosicaoNoDocumento);
            LerRegras(fase.Bancas, ChavesAlteradas(mudancas, false, fase.Chave, existentes, AssuntoDaBancaMantida.RegraDeDeliberacao), lugar, fase.Chave, lidas, recusas);
            LerItens(fase.Bancas, ChavesAlteradas(mudancas, false, fase.Chave, existentes, AssuntoDaBancaMantida.ItensDeConferencia), lugar, (false, fase.Chave), itens, recusas);
            LerImpedimentos(fase.Bancas, ChavesAlteradas(mudancas, false, fase.Chave, existentes, AssuntoDaBancaMantida.ImpedimentoDeQuemAvaliou), (false, fase.Chave), impedimentos);
        }
    }

    private static void LerEtapas(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, MudancaDaBancaMantida[] mudancas,
        Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> lidas, List<ParteRecusada> recusas, List<ItensLidosDaBanca> itens, List<ImpedimentoLidoDaBanca> impedimentos)
    {
        foreach (EtapaNoDocumento etapa in declaracoes.Etapas)
        {
            int posicao = configuracao.Avaliacao.Etapas.ToList().FindIndex(e => e.Chave.Valor == etapa.Chave);
            if (posicao < 0) continue;
            IEnumerable<string> existentes = configuracao.Avaliacao.Etapas[posicao].Bancas.Select(b => b.Chave.Valor);
            (string Lista, int Posicao, int PosicaoNoDocumento) lugar = ("etapas", posicao, etapa.PosicaoNoDocumento);
            LerRegras(etapa.Bancas, ChavesAlteradas(mudancas, true, etapa.Chave, existentes, AssuntoDaBancaMantida.RegraDeDeliberacao), lugar, etapa.Chave, lidas, recusas);
            LerItens(etapa.Bancas, ChavesAlteradas(mudancas, true, etapa.Chave, existentes, AssuntoDaBancaMantida.ItensDeConferencia), lugar, (true, etapa.Chave), itens, recusas);
            LerImpedimentos(etapa.Bancas, ChavesAlteradas(mudancas, true, etapa.Chave, existentes, AssuntoDaBancaMantida.ImpedimentoDeQuemAvaliou), (true, etapa.Chave), impedimentos);
        }
    }

    private static HashSet<string> ChavesAlteradas(MudancaDaBancaMantida[] mudancas, bool naEtapa, string lugar, IEnumerable<string> existentes, AssuntoDaBancaMantida assunto) =>
        mudancas.Where(m => m.NaEtapa == naEtapa && m.ChaveDoLugar == lugar && m.Assunto == assunto).Select(m => m.ChaveDaBanca)
            .Intersect(existentes, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);

    private static void LerImpedimentos(IReadOnlyList<BancaNoDocumento> bancas, HashSet<string> chaves,
        (bool NaEtapa, string Chave) identificacao, List<ImpedimentoLidoDaBanca> lidos)
    {
        foreach (BancaNoDocumento banca in bancas.Where(b => chaves.Contains(b.Chave)))
            lidos.Add(new(identificacao.NaEtapa, identificacao.Chave, ChaveLocal.Criar(banca.Chave).Value, banca.ImpedeQuemAvaliouDeJulgarORecurso));
    }

    private static void LerRegras(IReadOnlyList<BancaNoDocumento> bancas, HashSet<string> chaves, (string Lista, int Posicao, int PosicaoNoDocumento) lugar,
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

    private static void LerItens(IReadOnlyList<BancaNoDocumento> bancas, HashSet<string> chaves, (string Lista, int Posicao, int PosicaoNoDocumento) lugar,
        (bool NaEtapa, string Chave) identificacao, List<ItensLidosDaBanca> lidos, List<ParteRecusada> recusas)
    {
        string lista = identificacao.NaEtapa ? "bancas" : "bancasRequeridas";
        foreach (BancaNoDocumento banca in bancas.Where(b => chaves.Contains(b.Chave)))
        {
            ValorLido<IReadOnlyList<ItemDeConferencia>?> leitura = LeituraDosItensDeConferencia.Resolver(banca, lista);
            recusas.AddRange(BancasIncluidasNaRetificacao.Recusas(leitura.Recusas, lugar.Lista, lugar.Posicao, lugar.PosicaoNoDocumento));
            if (leitura.Recusas.Count == 0) lidos.Add(new(identificacao.NaEtapa, identificacao.Chave, ChaveLocal.Criar(banca.Chave).Value, leitura.Valor ?? []));
        }
    }
}
