namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;

public static class TurmaDeIngressoMapping
{
    public static TurmaDeIngressoDto ToDto(this TurmaDeIngresso turma)
    {
        ArgumentNullException.ThrowIfNull(turma);

        return new TurmaDeIngressoDto(
            turma.Id, turma.OfertaCursoId, turma.Numero, turma.Nome, turma.AnoDeIngresso, turma.PeriodoDeIngresso,
            turma.TotalDeVagas, turma.IdentificadorDoCurriculoNoSistemaAcademico);
    }
}
