namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As partes novas adotadas e a origem que guarda as recusas e posições do documento.</summary>
public sealed record InclusoesLidas(
    IReadOnlyList<FaseCronograma> Fases, IReadOnlyList<EtapaProcesso> Etapas, OrigemNoDocumento Origem)
{
    public IReadOnlyList<ParteRecusada> Recusas => Origem.PartesRecusadas;
}

/// <summary>Lê somente as fases e etapas que o processo ainda não tem.</summary>
public static class InclusoesDaRetificacao
{
    public static InclusoesLidas Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        ArgumentNullException.ThrowIfNull(configuracao);
        return LerPartes(declaracoes, cadastros, configuracao);
    }

    private static InclusoesLidas LerPartes(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao)
    {
        IReadOnlyList<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyList<EtapaProcesso> etapas = configuracao.Avaliacao.Etapas;
        OrigemNoDocumento origemAnterior = PeriodosRetificados.Das(declaracoes).OrigemDasPosicoes(configuracao);
        FasesLidas existentes = FasesExistentes(fases);
        FaseNoDocumento[] novasFases = [.. declaracoes.Fases.Where(f => !existentes.IdPelaChave.ContainsKey(f.Chave))];
        FasesLidas lidas = LeituraDasFases.Ler(novasFases, cadastros, fases.Select(f => f.Ordem).DefaultIfEmpty(0).Max() + 1,
            existentes, Posicoes(origemAnterior, CronogramaDoProcesso.ListaDasFases, fases.Count));
        HashSet<string> chaves = etapas.Select(e => e.Chave.Valor).ToHashSet(StringComparer.Ordinal);
        EtapaNoDocumento[] novasEtapas = [.. declaracoes.Etapas.Where(e => !chaves.Contains(e.Chave))];
        EtapasLidas etapasLidas = LeituraDasEtapas.Ler(novasEtapas, lidas, cadastros, etapas.Select(e => e.Ordem).DefaultIfEmpty(0).Max() + 1,
            Posicoes(origemAnterior, ListasDasEtapas.ListaDasEtapas, etapas.Count));
        return new([.. lidas.Fases.Skip(fases.Count)], etapasLidas.Etapas, OrigemNoDocumento.Reunir([lidas.Origem, .. etapasLidas.Origens]));
    }

    private static FasesLidas FasesExistentes(IReadOnlyList<FaseCronograma> fases) => new(
        fases, ChavesDasPartesLidas.PelaChave(fases.Select(f => (f.Chave.Valor, f.Codigo))),
        ChavesDasPartesLidas.IdPelaChave(fases.Select(f => (f.Chave.Valor, f.Id))),
        new HashSet<string>(StringComparer.Ordinal), OrigemNoDocumento.Identidade);

    private static int[] Posicoes(OrigemNoDocumento origem, string lista, int quantidade) =>
        [.. Enumerable.Range(0, quantidade).Select(i => origem.PosicaoDeOrigem(lista, i))];
}
