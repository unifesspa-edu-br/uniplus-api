namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class DistribuicoesDoProcessoReader : IDistribuicoesDoProcessoReader
{
    private const string Consulta = """
        WITH enviadas AS (
            SELECT id FROM selecao.inscricoes
            WHERE processo_seletivo_id = {0} AND situacao = {1}
        ), ultimos AS (
            SELECT DISTINCT ON (c.inscricao_id)
                c.inscricao_id, c.oferta_curso_id, c.oferta_curso_segunda_opcao_id,
                c.modalidades, c.modalidades_segunda_opcao
            FROM selecao.comprovantes_inscricao c
            JOIN enviadas i ON i.id = c.inscricao_id
            WHERE c.convocacao_id IS NULL
            ORDER BY c.inscricao_id, c.instante DESC, c.id DESC
        ), opcoes AS (
            SELECT inscricao_id, oferta_curso_id, 1 AS ordem, modalidades FROM ultimos WHERE oferta_curso_id IS NOT NULL
            UNION ALL
            SELECT inscricao_id, oferta_curso_segunda_opcao_id, 2, modalidades_segunda_opcao
            FROM ultimos WHERE oferta_curso_segunda_opcao_id IS NOT NULL
        ), contagens AS (
            SELECT oferta_curso_id, ordem, COUNT(*) AS inscricoes,
                COUNT(*) FILTER (WHERE modalidades IS NULL) AS sem_modalidade_apurada
            FROM opcoes GROUP BY oferta_curso_id, ordem
        ), modalidades AS (
            SELECT o.oferta_curso_id, o.ordem, m.valor->>'Codigo' AS codigo,
                CASE WHEN BOOL_OR(m.valor->>'Nome' IS NULL) THEN NULL ELSE MIN(m.valor->>'Nome') END AS nome,
                COUNT(DISTINCT o.inscricao_id) AS inscricoes
            FROM opcoes o CROSS JOIN LATERAL jsonb_array_elements(o.modalidades) AS m(valor)
            GROUP BY o.oferta_curso_id, o.ordem, m.valor->>'Codigo'
        )
        SELECT (SELECT COUNT(*) FROM enviadas) AS total_de_inscricoes_enviadas,
            c.oferta_curso_id AS oferta_curso_id, c.ordem AS ordem,
            c.inscricoes AS inscricoes, c.sem_modalidade_apurada AS sem_modalidade_apurada,
            m.codigo AS codigo, m.nome AS nome, m.inscricoes AS inscricoes_da_modalidade
        FROM (SELECT 1) total
        LEFT JOIN contagens c ON TRUE
        LEFT JOIN modalidades m ON m.oferta_curso_id = c.oferta_curso_id AND m.ordem = c.ordem
        ORDER BY c.oferta_curso_id, c.ordem, m.codigo
        """;

    private readonly UniPlusDbContext _contexto;

    public DistribuicoesDoProcessoReader(UniPlusDbContext contexto) => _contexto = contexto;

    public async Task<ContagensDasDistribuicoes> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        List<LinhaDaDistribuicao> linhas = await _contexto.Database
            .SqlQueryRaw<LinhaDaDistribuicao>(Consulta, processoSeletivoId, SituacaoInscricao.Enviada.Codigo())
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        ConferirModalidades(linhas);
        ContagemDaOpcaoDaOferta[] opcoes = linhas.Where(static linha => linha.OfertaCursoId.HasValue)
            .GroupBy(static linha => new { linha.OfertaCursoId, linha.Ordem, linha.Inscricoes, linha.SemModalidadeApurada })
            .Select(static grupo => new ContagemDaOpcaoDaOferta(
                grupo.Key.OfertaCursoId!.Value, grupo.Key.Ordem!.Value, grupo.Key.Inscricoes!.Value,
                grupo.Key.SemModalidadeApurada!.Value, grupo.Where(static linha => linha.InscricoesDaModalidade.HasValue)
                    .Select(static linha => new ContagemDaModalidade(linha.Codigo!, linha.Nome!, linha.InscricoesDaModalidade!.Value)).ToArray()))
            .ToArray();
        return new ContagensDasDistribuicoes(linhas.First().TotalDeInscricoesEnviadas, opcoes);
    }

    private static void ConferirModalidades(IEnumerable<LinhaDaDistribuicao> linhas)
    {
        foreach (LinhaDaDistribuicao linha in linhas)
        {
            if (linha.InscricoesDaModalidade.HasValue && (linha.Codigo is null || linha.Nome is null))
                throw new InvalidOperationException($"Modalidade inválida para a oferta {linha.OfertaCursoId}, ordem {linha.Ordem}.");
        }
    }

    private sealed class LinhaDaDistribuicao
    {
        public long TotalDeInscricoesEnviadas { get; init; }
        public Guid? OfertaCursoId { get; init; }
        public int? Ordem { get; init; }
        public long? Inscricoes { get; init; }
        public long? SemModalidadeApurada { get; init; }
        public string? Codigo { get; init; }
        public string? Nome { get; init; }
        public long? InscricoesDaModalidade { get; init; }
    }
}
