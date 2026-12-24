namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As partes novas adotadas e a origem que guarda as recusas e posições do documento.</summary>
public sealed record InclusoesLidas(
    IReadOnlyList<FaseCronograma> Fases, IReadOnlyList<EtapaProcesso> Etapas, OrigemNoDocumento Origem)
{
    public ColetaLida? FormulariosNovos { get; init; }

    public IReadOnlyDictionary<Guid, int> OrdensDasFasesMantidas { get; init; } = new Dictionary<Guid, int>();

    public IReadOnlyDictionary<Guid, string> FasesDasEtapasMantidas { get; init; } = new Dictionary<Guid, string>();

    /// <summary>A unidade que cuida das bancas de cada etapa mantida em que ela muda, pelo id da etapa; nula retira a declaração.</summary>
    public IReadOnlyDictionary<Guid, UnidadeResponsavelSnapshot?> UnidadesDasBancasMantidas { get; init; } = new Dictionary<Guid, UnidadeResponsavelSnapshot?>();

    public BancasIncluidasLidas? BancasIncluidas { get; init; }

    internal ConferenciasDasBancasPorChave ConferenciasDasFasesLidas { get; init; } = new([]);

    internal ConferenciasDasBancasPorChave ConferenciasDasEtapasLidas { get; init; } = new([]);

    internal ConferenciasDasBancasPorChave ConferenciasDasFases => BancasIncluidas is null ? ConferenciasDasFasesLidas : ConferenciasDasFasesLidas.Com(BancasIncluidas.ConferenciasDasFases);

    internal ConferenciasDasBancasPorChave ConferenciasDasEtapas => BancasIncluidas is null ? ConferenciasDasEtapasLidas : ConferenciasDasEtapasLidas.Com(BancasIncluidas.ConferenciasDasEtapas);

    public IReadOnlyList<MotivoEscolhidoComOrigem> Motivos { get; init; } = [];

    public IReadOnlyList<int> PosicoesDosMotivosAdotados { get; init; } = [];

    public IReadOnlyList<ParteRecusada> Recusas => Origem.PartesRecusadas;

    internal static InclusoesLidas Reunir(IReadOnlyList<FaseCronograma> fasesQueOProcessoJaTem, FasesLidas fases, EtapasLidas etapas, MotivosLidos motivos, ColetaLida coleta) =>
        new([.. fases.Fases.Where(fase => !fasesQueOProcessoJaTem.Any(existente => existente.Id == fase.Id))], etapas.Etapas,
            OrigemNoDocumento.Reunir([fases.Origem, .. etapas.Origens, OrigemNoDocumento.SoComPartesRecusadas(motivos.Origem.PartesRecusadas), coleta.Origem.SoComPartesEPosicoes()]))
        {
            FormulariosNovos = coleta,
            ConferenciasDasFasesLidas = fases.ConferenciasDasBancas,
            ConferenciasDasEtapasLidas = etapas.ConferenciasDasBancas,
            Motivos = motivos.Escolhidos,
            PosicoesDosMotivosAdotados = [.. Enumerable.Range(0, motivos.Escolhidos.Count)
                .Select(i => motivos.Origem.PosicaoDeOrigem(LeituraDosMotivosDoDocumento.Lista, i))],
        };
}

/// <summary>Lê somente as fases e etapas que o processo ainda não tem.</summary>
public static class InclusoesDaRetificacao
{
    public static InclusoesLidas Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao, int numeroDaVersaoQueNasce = 0, IReadOnlyList<MotivoNoDocumento>? publicados = null)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        ArgumentNullException.ThrowIfNull(configuracao);
        return LerPartes(declaracoes, cadastros, configuracao, numeroDaVersaoQueNasce, publicados ?? []);
    }

    private static InclusoesLidas LerPartes(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao, int numeroDaVersaoQueNasce, IReadOnlyList<MotivoNoDocumento> publicados)
    {
        IReadOnlyList<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyList<EtapaProcesso> etapas = configuracao.Avaliacao.Etapas;
        OrigemNoDocumento origemAnterior = PeriodosRetificados.Das(declaracoes).OrigemDasPosicoes(configuracao);
        PartesNovasDaRetificacao novas = PartesNovasDaRetificacao.De(declaracoes, configuracao);
        OrdensDasFasesDaRetificacao? ordens = OrdensDasFasesDaRetificacao.Calcular(declaracoes.Fases, fases);
        FasesLidas lidas = LerFases(novas, cadastros, fases, origemAnterior, ordens);
        EtapasLidas etapasLidas = LeituraDasEtapas.Ler(novas.Etapas, lidas, cadastros, etapas.Select(e => e.Ordem).DefaultIfEmpty(0).Max() + 1, Posicoes(origemAnterior, ListasDasEtapas.ListaDasEtapas, etapas.Count));
        (Dictionary<Guid, string> mudancas, OrigemNoDocumento recusasDasFases) = FasesDasEtapas(declaracoes.Etapas, etapas, lidas, OrigemNoDocumento.Reunir(etapasLidas.Origens));
        UnidadesDasBancasNaRetificacao unidades = UnidadesDasBancasNaRetificacao.Ler(declaracoes.Etapas, etapas, cadastros, OrigemNoDocumento.Reunir(etapasLidas.Origens));
        etapasLidas = etapasLidas with { Origens = [OrigemNoDocumento.Reunir([.. etapasLidas.Origens, recusasDasFases, unidades.Recusas]).ComRecusasNaOrdemDeOrigem()] };
        (IReadOnlyList<MotivoNoDocumento> Incluidos, IReadOnlyList<MotivoNoDocumento> Retirados, IReadOnlyList<MotivoNoDocumento> Mantidos) mudanca = MudancaNosMotivos.Separar(publicados, declaracoes.MotivosDeDecisao);
        MotivosLidos motivos = LerMotivos(declaracoes with { MotivosDeDecisao = mudanca.Incluidos }, cadastros, lidas, etapasLidas with { Etapas = [.. etapas, .. etapasLidas.Etapas] }, numeroDaVersaoQueNasce, mudanca.Mantidos);
        return InclusoesLidas.Reunir(fases, lidas, etapasLidas, motivos, LerFormulariosNovos(novas, declaracoes, cadastros, configuracao, lidas)) with
        { OrdensDasFasesMantidas = ordens?.Mantidas ?? new Dictionary<Guid, int>(), FasesDasEtapasMantidas = mudancas, UnidadesDasBancasMantidas = unidades.PorEtapa };
    }

    private static FasesLidas LerFases(PartesNovasDaRetificacao novas, CadastrosCitadosNoDocumento cadastros,
        IReadOnlyList<FaseCronograma> fases, OrigemNoDocumento origem, OrdensDasFasesDaRetificacao? ordens) =>
        LeituraDasFases.Ler(novas.Fases, cadastros, fases.Select(f => f.Ordem).DefaultIfEmpty(0).Max() + 1,
            FasesExistentes(fases), Posicoes(origem, CronogramaDoProcesso.ListaDasFases, fases.Count), ordens);

    private static (Dictionary<Guid, string> Mudancas, OrigemNoDocumento Recusas) FasesDasEtapas(
        IReadOnlyList<EtapaNoDocumento> declaradas, IReadOnlyList<EtapaProcesso> existentes, FasesLidas fases, OrigemNoDocumento posicoes)
    {
        Dictionary<Guid, string> mudancas = [];
        List<ParteRecusada> recusas = [];
        foreach (EtapaNoDocumento declarada in declaradas)
        {
            int posicao = existentes.ToList().FindIndex(e => e.Chave.Valor == declarada.Chave);
            if (posicao < 0) continue;
            EtapaProcesso etapa = existentes[posicao];
            ValorLido<string?> fase = LeituraDaFaseDaEtapa.LerDaEtapaMantida(declarada, etapa.Nome, fases);
            if (fase.Valor is { } codigo && codigo != etapa.FaseCodigo) mudancas[etapa.Id] = codigo;
            recusas.AddRange(fase.Recusas.Select(r => PartesRecusadasDasEtapas.DaParteDaEtapa(r, posicao, posicoes)));
        }
        return (mudancas, OrigemNoDocumento.SoComPartesRecusadas(recusas));
    }

    private static ColetaLida LerFormulariosNovos(PartesNovasDaRetificacao novas, DeclaracoesDoDocumento declaracoes,
        CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao, FasesLidas fases)
    {
        HashSet<string> enviados = declaracoes.Formularios.Where(static f => f.Codigo is not null).Select(static f => f.Codigo!).ToHashSet(StringComparer.Ordinal);
        FormularioProcesso[] mantidos = [.. configuracao.Coleta.Formularios.Where(f => enviados.Contains(f.Codigo.Valor))];
        HashSet<Guid> ids = mantidos.Select(static f => f.Id).ToHashSet();
        GrupoColetado[] grupos = [.. configuracao.Coleta.GruposColetados.Where(g => g.FormularioId is { } id && ids.Contains(id))];
        HashSet<string> dados = configuracao.Coleta.Itens.Where(i => i.FormularioId is { } id && ids.Contains(id)).Select(static i => i.DadoCodigo)
            .Concat(grupos.Select(static g => g.Codigo)).Concat(grupos.SelectMany(static g => g.Subitens.Select(static i => i.DadoCodigo)))
            .ToHashSet(StringComparer.Ordinal);
        DeclaracoesDoDocumento partes = PartesDaColeta(novas.FormulariosNovos, declaracoes.OpcoesDosDados);
        return ColetaLida.Ler(partes, cadastros, fases, dados);
    }

    private static DeclaracoesDoDocumento PartesDaColeta(IReadOnlyList<FormularioNoDocumento> formularios, IReadOnlyList<OpcoesDoDadoNoDocumento> opcoes)
    {
        HashSet<string> codigos = formularios.SelectMany(static f => f.Itens.Concat(f.Grupos.SelectMany(static g => g.Subitens)))
            .Select(static i => i.CodigoDoDado).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return new(new(null, null, null, null, null, null, null), [])
        { Formularios = formularios, OpcoesDosDados = [.. opcoes.Where(o => o.DadoCodigo is not null && codigos.Contains(o.DadoCodigo))] };
    }

    private static MotivosLidos LerMotivos(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros,
        FasesLidas fases, EtapasLidas etapas, int numeroDaVersaoQueNasce, IReadOnlyList<MotivoNoDocumento> mantidos)
    {
        if (declaracoes.MotivosDeDecisao.Count > 0 && numeroDaVersaoQueNasce <= 0) throw new ArgumentOutOfRangeException(nameof(numeroDaVersaoQueNasce));
        return LeituraDosMotivosDoDocumento.Ler(declaracoes, cadastros, fases, etapas, numeroDaVersaoQueNasce, mantidos);
    }

    private static FasesLidas FasesExistentes(IReadOnlyList<FaseCronograma> fases) => new(
        fases, ChavesDasPartesLidas.PelaChave(fases.Select(f => (f.Chave.Valor, f.Codigo))),
        ChavesDasPartesLidas.IdPelaChave(fases.Select(f => (f.Chave.Valor, f.Id))),
        new HashSet<string>(StringComparer.Ordinal), OrigemNoDocumento.Identidade);

    private static int[] Posicoes(OrigemNoDocumento origem, string lista, int quantidade) =>
        [.. Enumerable.Range(0, quantidade).Select(i => origem.PosicaoDeOrigem(lista, i))];
}
