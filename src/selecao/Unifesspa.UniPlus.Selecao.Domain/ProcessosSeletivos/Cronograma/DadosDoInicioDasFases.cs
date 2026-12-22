namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os dados do processo com o instante em que aconteceram, que podem iniciar uma fase: o ato publicado, a importação de
/// notas, a inscrição recebida, o envio ao INEP e o início da avaliação no lugar. Só vale o dado que já tinha
/// acontecido no instante consultado.
/// </summary>
public sealed record DadosDoInicioDasFases(
    IReadOnlyList<AtoPublicadoNoLugar> Atos,
    IReadOnlyList<ImportacaoDeNotasNaEtapa> Importacoes,
    IReadOnlyList<DateTimeOffset> InscricoesRecebidas,
    IReadOnlyList<EnvioAoInepDaEtapa> EnviosAoInep,
    IReadOnlyList<AvaliacaoIniciadaNoLugar> AvaliacoesIniciadas,
    IReadOnlyList<ChamadaPublicadaNaFase> Chamadas)
{
    /// <summary>Os dados que já tinham acontecido no instante, inclusive nele.</summary>
    public DadosDoInicioDasFases AteOInstante(DateTimeOffset instante) => new(
        [.. Atos.Where(a => a.Instante <= instante)],
        [.. Importacoes.Where(i => i.Instante <= instante)],
        [.. InscricoesRecebidas.Where(i => i <= instante)],
        [.. EnviosAoInep.Where(e => e.Instante <= instante)],
        [.. AvaliacoesIniciadas.Where(a => a.Instante <= instante)],
        [.. Chamadas.Where(c => c.Instante <= instante)]);

    /// <summary>
    /// O instante da primeira publicação do item, a que o edital considera publicada; nulo quando o item ainda não saiu. Vale
    /// o ato que já tinha acontecido: quem filtra os dados por instante (<see cref="AteOInstante"/>) já tirou os posteriores.
    /// </summary>
    public DateTimeOffset? PrimeiraPublicacaoDe(IdentidadeDoItemDoEdital item) =>
        Atos.Where(a => a.Item == item).Select(static a => (DateTimeOffset?)a.Instante).Min();
}

/// <summary>
/// A publicação do ato de um item do edital, no lugar que o item declara: a fase de origem ou a etapa. Exatamente uma das
/// duas identidades está preenchida; a identidade vazia é a de uma fase ou etapa cujo registro veio sem identificador. O item
/// identifica o que foi publicado, pelo lugar, pelo tipo de ato e pelo papel, e é o que mostra que o resultado definitivo de
/// uma fase saiu.
/// </summary>
public sealed record AtoPublicadoNoLugar(Guid? TipoFaseOrigemId, Guid? EtapaProcessoId, DateTimeOffset Instante, IdentidadeDoItemDoEdital? Item = null);

/// <summary>A importação de notas numa etapa: a importação guarda a versão divulgada contra a qual executou.</summary>
public sealed record ImportacaoDeNotasNaEtapa(Guid EtapaId, Guid VersaoId, DateTimeOffset Instante);

/// <summary>A geração do envio ao INEP numa etapa: o registro não guarda a versão, vale a vigente no instante.</summary>
public sealed record EnvioAoInepDaEtapa(Guid EtapaId, DateTimeOffset Instante);

/// <summary>A publicação de uma chamada: a chave da fase, a versão que a chamada fixou e o instante da publicação.</summary>
public sealed record ChamadaPublicadaNaFase(string FaseChave, Guid VersaoId, DateTimeOffset Instante);

/// <summary>O instante em que a avaliação começou num lugar, por decisão ou por registro de avaliação.</summary>
public sealed record AvaliacaoIniciadaNoLugar(LugarDaDecisao Lugar, DateTimeOffset Instante);
