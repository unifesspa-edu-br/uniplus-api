namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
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

    public IReadOnlyList<RecursoLidoDaBanca> Recursos { get; init; } = [];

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

    internal bool ComBancasNaFase(string chave) => DasFases.ContainsKey(chave) || Itens.Any(i => i.Lugar == LugarDaBanca.Fase && i.ChaveDoLugar == chave) || Modalidades.Any(m => m.Lugar == LugarDaBanca.Fase && m.ChaveDoLugar == chave) || Recursos.Any(r => r.Lugar == LugarDaBanca.Fase && r.ChaveDoLugar == chave);

    internal bool ComBancasNaEtapa(string chave) => DasEtapas.ContainsKey(chave) || Itens.Any(i => i.Lugar == LugarDaBanca.Etapa && i.ChaveDoLugar == chave) || Modalidades.Any(m => m.Lugar == LugarDaBanca.Etapa && m.ChaveDoLugar == chave) || Recursos.Any(r => r.Lugar == LugarDaBanca.Etapa && r.ChaveDoLugar == chave);
}

/// <summary>Os itens declarados para uma banca mantida.</summary>
public sealed record ItensLidosDaBanca(LugarDaBanca Lugar, string ChaveDoLugar, ChaveLocal Banca, IReadOnlyList<ItemDeConferencia> Itens);

/// <summary>As modalidades declaradas para uma banca mantida.</summary>
public sealed record ModalidadesLidasDaBanca(LugarDaBanca Lugar, string ChaveDoLugar, ChaveLocal Banca, IReadOnlyList<ModalidadeDaConvocacaoCopiada>? Modalidades);

/// <summary>A declaração de impedimento de uma banca mantida.</summary>
public sealed record ImpedimentoLidoDaBanca(LugarDaBanca Lugar, string ChaveDoLugar, ChaveLocal Banca, bool? ImpedeQuemAvaliouDeJulgarORecurso);

public sealed record RecursoLidoDaBanca(LugarDaBanca Lugar, string ChaveDoLugar, ChaveLocal Banca,
    CriterioDeAtribuicaoDoRecurso? Criterio, bool? RedesignarAnalise, bool? RedesignarRecurso, BancaQueJulgaORecurso? Julgamento);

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
        List<RecursoLidoDaBanca> recursos = [];
        foreach (LugarDeBanca lugar in LugaresDeBanca(declaracoes, configuracao))
            LerLugar(lugar, mudancas, lugar.Lugar == LugarDaBanca.Etapa ? etapas : fases, recusas, itens, impedimentos, recursos);
        return new(fases, etapas, OrigemNoDocumento.SoComPartesRecusadas(recusas)) { Itens = itens, Impedimentos = impedimentos, Recursos = recursos };
    }

    private static void LerRecursos(LugarDeBanca lugar, HashSet<string> chaves, List<RecursoLidoDaBanca> lidos, List<ParteRecusada> recusas)
    {
        foreach (BancaNoDocumento banca in lugar.Bancas.Where(b => chaves.Contains(b.Chave)))
        {
            (CriterioDeAtribuicaoDoRecurso? criterio, BancaQueJulgaORecurso? julgamento, RecusaDaParte[] erros) = DeclaracoesDaBancaLidas.LerDeclaracoesDoRecurso(banca, lugar.ListaDeBancas);
            recusas.AddRange(BancasIncluidasNaRetificacao.Recusas(erros, lugar.Posicoes.Lista, lugar.Posicao, lugar.PosicaoNoDocumento));
            if (erros.Length == 0) lidos.Add(new(lugar.Lugar, lugar.Chave, ChaveLocal.Criar(banca.Chave).Value,
                criterio, banca.PresidenciaPodeRedesignarAnalise, banca.PresidenciaPodeRedesignarRecurso, julgamento));
        }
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
        foreach (LugarDeBanca lugar in LugaresDeBanca(declaracoes, configuracao))
            LerModalidades(lugar, lugar.ChavesAlteradas(mudancas, AssuntoDaBancaMantida.ModalidadesDaConvocacao), cadastros, modalidades, recusas);
        return lidas with { Modalidades = modalidades, Origem = OrigemNoDocumento.SoComPartesRecusadas(recusas) };
    }

    private static void LerModalidades(LugarDeBanca lugar, HashSet<string> chaves, CadastrosCitadosNoDocumento cadastros,
        List<ModalidadesLidasDaBanca> lidas, List<ParteRecusada> recusas)
    {
        foreach (BancaNoDocumento banca in lugar.Bancas.Where(item => chaves.Contains(item.Chave)))
        {
            ValorLido<IReadOnlyList<ModalidadeDaConvocacaoCopiada>?> leitura = LeituraDasModalidadesDaBanca.Ler(banca, cadastros, lugar.ListaDeBancas, ValorCitadoNaRecusa.De(banca.Chave));
            recusas.AddRange(BancasIncluidasNaRetificacao.Recusas(leitura.Recusas, lugar.Posicoes.Lista, lugar.Posicao, lugar.PosicaoNoDocumento));
            if (leitura.Recusas.Count == 0) lidas.Add(new(lugar.Lugar, lugar.Chave, ChaveLocal.Criar(banca.Chave).Value, leitura.Valor));
        }
    }

    private sealed record LugarDeBanca(LugarDaBanca Lugar, string Chave, string ListaDeBancas, int Posicao,
        int PosicaoNoDocumento, IReadOnlyList<BancaNoDocumento> Bancas, IEnumerable<string> Existentes)
    {
        public (string Lista, int Posicao, int PosicaoNoDocumento) Posicoes => (Lugar == LugarDaBanca.Etapa ? "etapas" : "fases", Posicao, PosicaoNoDocumento);

        public (LugarDaBanca Lugar, string Chave) Identificacao => (Lugar, Chave);

        public HashSet<string> ChavesAlteradas(MudancaDaBancaMantida[] mudancas, AssuntoDaBancaMantida assunto) =>
            BancasMantidasNaRetificacao.ChavesAlteradas(mudancas, Lugar, Chave, Existentes, assunto);
    }

    private static IEnumerable<LugarDeBanca> LugaresDeBanca(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao)
    {
        foreach (FaseNoDocumento fase in declaracoes.Fases)
        {
            int posicao = configuracao.Cronograma.CronogramaFases.ToList().FindIndex(f => f.Chave.Valor == fase.Chave);
            if (posicao >= 0) yield return new(LugarDaBanca.Fase, fase.Chave, AlteracoesDoDocumento.CampoDasBancasDaFase, posicao, fase.PosicaoNoDocumento,
                fase.Bancas, configuracao.Cronograma.CronogramaFases[posicao].BancasRequeridas.Select(b => b.Chave.Valor));
        }
        foreach (EtapaNoDocumento etapa in declaracoes.Etapas)
        {
            int posicao = configuracao.Avaliacao.Etapas.ToList().FindIndex(e => e.Chave.Valor == etapa.Chave);
            if (posicao >= 0) yield return new(LugarDaBanca.Etapa, etapa.Chave, AlteracoesDoDocumento.CampoDasBancasDaEtapa, posicao, etapa.PosicaoNoDocumento,
                etapa.Bancas, configuracao.Avaliacao.Etapas[posicao].Bancas.Select(b => b.Chave.Valor));
        }
    }

    private static void LerLugar(LugarDeBanca lugar, MudancaDaBancaMantida[] mudancas,
        Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> lidas, List<ParteRecusada> recusas,
        List<ItensLidosDaBanca> itens, List<ImpedimentoLidoDaBanca> impedimentos, List<RecursoLidoDaBanca> recursos)
    {
        LerRegras(lugar.Bancas, lugar.ChavesAlteradas(mudancas, AssuntoDaBancaMantida.RegraDeDeliberacao), lugar.Posicoes, lugar.Chave, lidas, recusas);
        LerItens(lugar.Bancas, lugar.ChavesAlteradas(mudancas, AssuntoDaBancaMantida.ItensDeConferencia), lugar.Posicoes, lugar.Identificacao, itens, recusas);
        LerImpedimentos(lugar.Bancas, lugar.ChavesAlteradas(mudancas, AssuntoDaBancaMantida.ImpedimentoDeQuemAvaliou), lugar.Identificacao, impedimentos);
        LerRecursos(lugar, lugar.ChavesAlteradas(mudancas, AssuntoDaBancaMantida.DeclaracoesDoRecurso), recursos, recusas);
    }

    private static HashSet<string> ChavesAlteradas(MudancaDaBancaMantida[] mudancas, LugarDaBanca lugarDaBanca, string lugar, IEnumerable<string> existentes, AssuntoDaBancaMantida assunto) =>
        mudancas.Where(m => m.Lugar == lugarDaBanca && m.ChaveDoLugar == lugar && m.Assunto == assunto).Select(m => m.ChaveDaBanca)
            .Intersect(existentes, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);

    private static void LerImpedimentos(IReadOnlyList<BancaNoDocumento> bancas, HashSet<string> chaves,
        (LugarDaBanca Lugar, string Chave) identificacao, List<ImpedimentoLidoDaBanca> lidos)
    {
        foreach (BancaNoDocumento banca in bancas.Where(b => chaves.Contains(b.Chave)))
            lidos.Add(new(identificacao.Lugar, identificacao.Chave, ChaveLocal.Criar(banca.Chave).Value, banca.ImpedeQuemAvaliouDeJulgarORecurso));
    }

    private static void LerRegras(IReadOnlyList<BancaNoDocumento> bancas, HashSet<string> chaves, (string Lista, int Posicao, int PosicaoNoDocumento) lugar,
        string chaveDoLugar, Dictionary<string, IReadOnlyList<RegraLidaDaBanca>> lidas, List<ParteRecusada> recusas)
    {
        List<RegraLidaDaBanca> regras = [];
        string lista = lugar.Lista == "fases" ? AlteracoesDoDocumento.CampoDasBancasDaFase : AlteracoesDoDocumento.CampoDasBancasDaEtapa;
        foreach (BancaNoDocumento banca in bancas.Where(b => chaves.Contains(b.Chave)))
        {
            (RegraDeDeliberacao? regra, RecusaDaParte[] recusasDaRegra) = DeclaracoesDaBancaLidas.LerRegra(banca, lista);
            recusas.AddRange(BancasIncluidasNaRetificacao.Recusas(recusasDaRegra, lugar.Lista, lugar.Posicao, lugar.PosicaoNoDocumento));
            if (recusasDaRegra.Length == 0) regras.Add(new(ChaveLocal.Criar(banca.Chave).Value, regra));
        }
        if (regras.Count > 0 || bancas.Any(b => chaves.Contains(b.Chave))) lidas.Add(chaveDoLugar, regras);
    }

    private static void LerItens(IReadOnlyList<BancaNoDocumento> bancas, HashSet<string> chaves, (string Lista, int Posicao, int PosicaoNoDocumento) lugar,
        (LugarDaBanca Lugar, string Chave) identificacao, List<ItensLidosDaBanca> lidos, List<ParteRecusada> recusas)
    {
        string lista = identificacao.Lugar == LugarDaBanca.Etapa ? AlteracoesDoDocumento.CampoDasBancasDaEtapa : AlteracoesDoDocumento.CampoDasBancasDaFase;
        foreach (BancaNoDocumento banca in bancas.Where(b => chaves.Contains(b.Chave)))
        {
            ValorLido<IReadOnlyList<ItemDeConferencia>?> leitura = LeituraDosItensDeConferencia.Resolver(banca, lista);
            recusas.AddRange(BancasIncluidasNaRetificacao.Recusas(leitura.Recusas, lugar.Lista, lugar.Posicao, lugar.PosicaoNoDocumento));
            if (leitura.Recusas.Count == 0) lidos.Add(new(identificacao.Lugar, identificacao.Chave, ChaveLocal.Criar(banca.Chave).Value, leitura.Valor ?? []));
        }
    }
}
