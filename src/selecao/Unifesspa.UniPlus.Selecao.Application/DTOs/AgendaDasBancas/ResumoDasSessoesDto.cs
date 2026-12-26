namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>O que a tela da agenda precisa antes de listar as sessões.</summary>
/// <param name="Chamadas">As chamadas que encaminharam convocações à banca, em ordem de número.</param>
public sealed record ResumoDasSessoesDto(IReadOnlyList<ChamadaDaAgendaDto> Chamadas);

/// <param name="Id">O identificador da chamada.</param>
/// <param name="Numero">O número da chamada no processo, a partir de 1.</param>
/// <param name="FormaDaSessao">A forma que a banca declara no edital da chamada; ausente quando ela não declara nenhuma, e então não se agenda.</param>
/// <param name="PrimeiroDiaPermitido">O primeiro dia em que a banca pode se reunir com as pessoas da chamada, no fuso de Belém.</param>
/// <param name="MotivosDaFalta">Os motivos com que se registra a falta, como o edital da chamada os declara; sem nenhum, só se registra a presença.</param>
public sealed record ChamadaDaAgendaDto(
    Guid Id,
    int Numero,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CodigoComRotulo<FormaDaSessao>? FormaDaSessao,
    DateOnly PrimeiroDiaPermitido,
    IReadOnlyList<MotivoDaFaltaDto> MotivosDaFalta);

/// <param name="Id">O identificador que o registro da falta informa.</param>
/// <param name="Codigo">O código do motivo.</param>
/// <param name="Descricao">O texto do motivo no edital da chamada.</param>
public sealed record MotivoDaFaltaDto(Guid Id, string Codigo, string Descricao);
