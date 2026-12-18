namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Confere limites e unicidade das turmas pertencentes a uma oferta.</summary>
internal sealed class TurmasDeIngressoDaOferta(IReadOnlyCollection<TurmaDeIngresso> turmas, int? limiteAnual)
{
    public IReadOnlyList<FieldError> Conferir(ValidacaoDaTurmaDeIngresso campos, Guid? excluirId)
    {
        TurmaDeIngresso[] outras = [.. turmas.Where(t => t.Id != excluirId)];
        var erros = new List<FieldError>();
        ConferirVagas(campos, outras, erros);
        ConferirNumero(campos, outras, erros);
        ConferirNome(campos, outras, erros);
        return erros;
    }

    public bool ExcedeLimite(int limite) => turmas.GroupBy(t => t.AnoDeIngresso).Any(g => g.Sum(t => (long)t.TotalDeVagas) > limite);

    private void ConferirVagas(ValidacaoDaTurmaDeIngresso campos, TurmaDeIngresso[] outras, List<FieldError> erros)
    {
        if (limiteAnual is { } limite && campos.Ano is { } ano && campos.Vagas is { } vagas
            && outras.Where(t => t.AnoDeIngresso == ano).Sum(t => (long)t.TotalDeVagas) + vagas > limite)
        {
            erros.Add(Recusa("totalDeVagas", TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas, "A soma das vagas do ano supera as vagas anuais autorizadas."));
        }
    }

    private static void ConferirNumero(ValidacaoDaTurmaDeIngresso campos, TurmaDeIngresso[] outras, List<FieldError> erros)
    {
        if (campos.Ano is { } ano && campos.Numero is { } numero && outras.Any(t => t.AnoDeIngresso == ano && t.Numero == numero))
        {
            erros.Add(Recusa("numero", TurmaDeIngressoErrorCodes.NumeroJaEmUso, "Já existe turma com esse número no ano."));
        }
    }

    private static void ConferirNome(ValidacaoDaTurmaDeIngresso campos, TurmaDeIngresso[] outras, List<FieldError> erros)
    {
        if (campos.Ano is { } ano && campos.Periodo is { } periodo && campos.Nome is { } nome
            && outras.Any(t => t.AnoDeIngresso == ano && t.PeriodoDeIngresso == periodo && t.NomeParaComparacao == TurmaDeIngresso.NormalizarNome(nome)))
        {
            erros.Add(Recusa("nome", TurmaDeIngressoErrorCodes.NomeJaEmUso, "Já existe turma com esse nome no período."));
        }
    }

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
