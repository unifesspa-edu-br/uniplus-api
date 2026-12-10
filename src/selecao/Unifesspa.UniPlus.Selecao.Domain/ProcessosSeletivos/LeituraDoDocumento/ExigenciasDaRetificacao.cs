namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê as exigências usando as identidades do processo e das versões publicadas.</summary>
public static class ExigenciasDaRetificacao
{
    /// <summary>Relaciona as exigências preservadas às posições no documento enviado.</summary>
    internal static OrigemNoDocumento OrigemDasPosicoes(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao)
    {
        IReadOnlyList<ExigenciaNoDocumento> enviadas = declaracoes.Exigencias?.Exigencias ?? [];
        IReadOnlyList<DocumentoExigido> gravadas = configuracao.Exigencias.DocumentosExigidos;
        Dictionary<string, int> posicoes = enviadas.Where(static e => e.Chave is not null)
            .GroupBy(static e => e.Chave!, StringComparer.Ordinal)
            .ToDictionary(static grupo => grupo.Key, static grupo => grupo.First().PosicaoNoDocumento, StringComparer.Ordinal);
        if (gravadas.Any(e => !posicoes.ContainsKey(e.Chave.Valor))) return OrigemNoDocumento.Identidade;
        Dictionary<string, IReadOnlyList<int>> listas = new(StringComparer.Ordinal)
        {
            [PartesRecusadasDasExigencias.ListaDasExigencias] = [.. gravadas.Select(e => posicoes[e.Chave.Valor])],
        };
        return new OrigemNoDocumento(listas, []);
    }

    public static ExigenciasLidas Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros,
        ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, Guid> identidadesPublicadas)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(identidadesPublicadas);
        IReadOnlyList<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyList<EtapaProcesso> etapas = configuracao.Avaliacao.Etapas;
        FasesLidas fasesLidas = new(fases, ChavesDasPartesLidas.PelaChave(fases.Select(f => (f.Chave.Valor, f.Codigo))),
            ChavesDasPartesLidas.IdPelaChave(fases.Select(f => (f.Chave.Valor, f.Id))), new HashSet<string>(StringComparer.Ordinal), OrigemNoDocumento.Identidade);
        EtapasLidas etapasLidas = new(etapas, ChavesDasPartesLidas.IdPelaChave(etapas.Select(e => (e.Chave.Valor, e.Id))),
            new HashSet<string>(StringComparer.Ordinal), [], []);
        IReadOnlyDictionary<string, DocumentoExigido> gravadas = ChavesDasPartesLidas.PelaChave(
            configuracao.Exigencias.DocumentosExigidos.Select(d => (d.Chave.Valor, d)));
        return ExigenciasLidas.Ler(declaracoes, cadastros, fasesLidas, etapasLidas, new ExigenciasConhecidasPelaChave(gravadas, identidadesPublicadas));
    }
}
