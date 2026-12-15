namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As partes novas adotadas e a origem que guarda as recusas e posições do documento.</summary>
public sealed record InclusoesLidas(
    IReadOnlyList<FaseCronograma> Fases, IReadOnlyList<EtapaProcesso> Etapas, OrigemNoDocumento Origem)
{
    public BancasIncluidasLidas? BancasIncluidas { get; init; }

    internal ConferenciasDasBancasPorChave ConferenciasDasFasesLidas { get; init; } = new([]);

    internal ConferenciasDasBancasPorChave ConferenciasDasEtapasLidas { get; init; } = new([]);

    internal ConferenciasDasBancasPorChave ConferenciasDasFases => BancasIncluidas is null ? ConferenciasDasFasesLidas : ConferenciasDasFasesLidas.Com(BancasIncluidas.ConferenciasDasFases);

    internal ConferenciasDasBancasPorChave ConferenciasDasEtapas => BancasIncluidas is null ? ConferenciasDasEtapasLidas : ConferenciasDasEtapasLidas.Com(BancasIncluidas.ConferenciasDasEtapas);

    public IReadOnlyList<MotivoEscolhidoComOrigem> Motivos { get; init; } = [];

    public IReadOnlyList<int> PosicoesDosMotivosAdotados { get; init; } = [];

    public IReadOnlyList<ParteRecusada> Recusas => Origem.PartesRecusadas;

    internal static InclusoesLidas Reunir(int fasesQueOProcessoJaTem, FasesLidas fases, EtapasLidas etapas, MotivosLidos motivos) =>
        new([.. fases.Fases.Skip(fasesQueOProcessoJaTem)], etapas.Etapas,
            OrigemNoDocumento.Reunir([fases.Origem, .. etapas.Origens, OrigemNoDocumento.SoComPartesRecusadas(motivos.Origem.PartesRecusadas)]))
        {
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
        FasesLidas existentes = FasesExistentes(fases);
        PartesNovasDaRetificacao novas = PartesNovasDaRetificacao.De(declaracoes, configuracao);
        IReadOnlyList<FaseNoDocumento> novasFases = novas.Fases;
        FasesLidas lidas = LeituraDasFases.Ler(novasFases, cadastros, fases.Select(f => f.Ordem).DefaultIfEmpty(0).Max() + 1,
            existentes, Posicoes(origemAnterior, CronogramaDoProcesso.ListaDasFases, fases.Count));
        IReadOnlyList<EtapaNoDocumento> novasEtapas = novas.Etapas;
        EtapasLidas etapasLidas = LeituraDasEtapas.Ler(novasEtapas, lidas, cadastros, etapas.Select(e => e.Ordem).DefaultIfEmpty(0).Max() + 1,
            Posicoes(origemAnterior, ListasDasEtapas.ListaDasEtapas, etapas.Count));
        (IReadOnlyList<MotivoNoDocumento> Incluidos, IReadOnlyList<MotivoNoDocumento> Retirados, IReadOnlyList<MotivoNoDocumento> Mantidos) mudanca = MudancaNosMotivos.Separar(publicados, declaracoes.MotivosDeDecisao);
        MotivosLidos motivos = LerMotivos(declaracoes with { MotivosDeDecisao = mudanca.Incluidos }, cadastros, lidas, etapasLidas with { Etapas = [.. etapas, .. etapasLidas.Etapas] }, numeroDaVersaoQueNasce, mudanca.Mantidos);
        return InclusoesLidas.Reunir(fases.Count, lidas, etapasLidas, motivos);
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
