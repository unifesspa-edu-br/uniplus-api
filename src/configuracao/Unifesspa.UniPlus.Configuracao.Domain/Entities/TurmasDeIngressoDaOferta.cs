namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// As turmas de ingresso que uma oferta já tem, com as conferências que olham umas às outras: a soma das vagas do ano contra
/// as vagas anuais autorizadas, o número em uso no ano e o nome em uso no período. Não faz I/O: a oferta a monta sobre as turmas
/// que o repositório carregou, já sob a trava da oferta. Na alteração, <c>excetoId</c> é a turma que está sendo alterada, que
/// não conta contra si mesma.
/// </summary>
internal sealed class TurmasDeIngressoDaOferta(IReadOnlyList<TurmaDeIngresso> turmas, int? vagasAnuaisAutorizadas)
{
    /// <summary>
    /// As recusas das três conferências, na ordem: soma das vagas, número e nome; cada uma só roda quando os campos de que
    /// depende foram aceitos.
    /// </summary>
    public IReadOnlyList<FieldError> Conferir(AceitosDaTurmaDeIngresso aceitos, Guid? excetoId) =>
    [
        .. VagasDoAnoAcimaDasAutorizadas(aceitos, excetoId),
        .. NumeroEmUsoNoAno(aceitos, excetoId),
        .. NomeEmUsoNoPeriodo(aceitos, excetoId),
    ];

    /// <summary>
    /// A maior soma de vagas entre os anos que têm turma; zero sem turma. Uma oferta não pode baixar as vagas anuais para
    /// menos que isso. A soma é em <see cref="long"/>: o total de vagas de cada turma não tem limite de cima, e a soma de
    /// várias turmas passaria do maior <see cref="int"/>.
    /// </summary>
    public long MaiorSomaDeVagasPorAno() =>
        turmas.GroupBy(static turma => turma.AnoDeIngresso)
            .Select(static ano => ano.Sum(static turma => (long)turma.TotalDeVagas))
            .DefaultIfEmpty(0L)
            .Max();

    // Oferta sem vagas anuais declaradas não tem limite; com zero vagas anuais nenhuma turma cabe.
    private IEnumerable<FieldError> VagasDoAnoAcimaDasAutorizadas(AceitosDaTurmaDeIngresso aceitos, Guid? excetoId)
    {
        if (vagasAnuaisAutorizadas is not { } autorizadas || !aceitos.PermiteConferirASoma)
        {
            yield break;
        }

        long ja = turmas
            .Where(turma => turma.AnoDeIngresso == aceitos.AnoDeIngresso && turma.Id != excetoId)
            .Sum(static turma => (long)turma.TotalDeVagas);
        if (ja + aceitos.TotalDeVagas > autorizadas)
        {
            yield return new("totalDeVagas", new DomainError(
                TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas,
                "A soma das vagas das turmas do ano não pode passar das vagas anuais autorizadas da oferta."));
        }
    }

    private IEnumerable<FieldError> NumeroEmUsoNoAno(AceitosDaTurmaDeIngresso aceitos, Guid? excetoId)
    {
        if (aceitos.PermiteConferirONumero
            && turmas.Any(turma => turma.Id != excetoId && turma.AnoDeIngresso == aceitos.AnoDeIngresso && turma.Numero == aceitos.Numero))
        {
            yield return RecusasDaTurmaDeIngresso.NumeroEmUsoNoAno();
        }
    }

    // O nome é comparado sem diferenciar maiúsculas, minúsculas e acentos; o nome aceito já vem sem espaços nas pontas.
    private IEnumerable<FieldError> NomeEmUsoNoPeriodo(AceitosDaTurmaDeIngresso aceitos, Guid? excetoId)
    {
        if (!aceitos.PermiteConferirONome)
        {
            yield break;
        }

        if (turmas.Any(turma => turma.Id != excetoId && TemOMesmoNomeNoPeriodo(turma, aceitos)))
        {
            yield return RecusasDaTurmaDeIngresso.NomeEmUsoNoPeriodo();
        }
    }

    private static bool TemOMesmoNomeNoPeriodo(TurmaDeIngresso turma, AceitosDaTurmaDeIngresso aceitos) =>
        turma.AnoDeIngresso == aceitos.AnoDeIngresso
        && turma.PeriodoDeIngresso == aceitos.PeriodoDeIngresso
        && turma.NomeNaFormaDeComparacao == FormaParaComparacao.De(aceitos.Nome!);
}
