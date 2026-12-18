namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;

public static class CalendarioDiasUteisMapping
{
    public static CalendarioDiasUteisDto ToDto(this CalendarioDiasUteis calendario)
    {
        ArgumentNullException.ThrowIfNull(calendario);
        return new CalendarioDiasUteisDto(
            calendario.Id,
            calendario.VersaoDoCalendario,
            calendario.Vigente,
            [.. calendario.DiasNaoUteis.Select(ToDto)],
            calendario.Cobertura?.Inicio,
            calendario.Cobertura?.Fim,
            calendario.CreatedAt);
    }

    public static CalendarioDiasUteisResumoDto ToResumoDto(this CalendarioDiasUteis calendario)
    {
        ArgumentNullException.ThrowIfNull(calendario);
        return new CalendarioDiasUteisResumoDto(
            calendario.Id,
            calendario.VersaoDoCalendario,
            calendario.Vigente,
            calendario.Cobertura?.Inicio,
            calendario.Cobertura?.Fim,
            calendario.CreatedAt);
    }

    private static DiaNaoUtilDto ToDto(DiaNaoUtil dia) =>
        new(
            dia.Id,
            CodigoComRotulo<Abrangencia>.De(dia.Abrangencia),
            dia.MunicipioIbge,
            dia.MunicipioNome,
            dia.MunicipioUf,
            dia.Uf,
            dia.Data,
            dia.Descricao);
}
