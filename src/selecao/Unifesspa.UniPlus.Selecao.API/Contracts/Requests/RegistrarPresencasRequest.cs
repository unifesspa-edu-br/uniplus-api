namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Pedido para registrar ou corrigir a presença ou a falta de pessoas de uma sessão da banca, todas ou nenhuma.</summary>
/// <param name="Registros">De 1 a 100 registros, um por pessoa.</param>
/// <param name="JustificativaDaCorrecao">
/// Por que se corrige, de até 500 caracteres: obrigatória quando algum registro muda um já feito, e ausente quando nenhum muda. É guardada
/// cifrada.
/// </param>
public sealed record RegistrarPresencasRequest(
    [property: ObrigatorioNoContrato] IReadOnlyList<PresencaNaSessaoRequest>? Registros,
    string? JustificativaDaCorrecao = null)
{
    // O pedido traz dado protegido: a impressão padrão do registro o levaria aos logs.
    public override string ToString() => nameof(RegistrarPresencasRequest);

    // O item nulo segue vazio, para ser recusado no lugar dele, sem mudar a posição dos demais.
    internal IReadOnlyList<PresencaInformada>? ParaOComando() => Converter(Registros);

    internal static IReadOnlyList<PresencaInformada>? Converter(IReadOnlyList<PresencaNaSessaoRequest>? registros) => registros is null
        ? null
        : [.. registros.Select(static (PresencaNaSessaoRequest? item) => new PresencaInformada(item?.ParticipacaoId, item?.Situacao, item?.MotivoId))];
}

/// <summary>A presença ou a falta de uma pessoa.</summary>
/// <param name="ParticipacaoId">A participação da pessoa, como a consulta das sessões a devolve.</param>
/// <param name="Situacao">Se a pessoa compareceu ou faltou.</param>
/// <param name="MotivoId">O motivo da falta, entre os que o resumo das sessões devolve para a chamada: obrigatório na falta e ausente na presença.</param>
public sealed record PresencaNaSessaoRequest(
    [property: ObrigatorioNoContrato] Guid? ParticipacaoId,
    [property: ObrigatorioNoContrato, AceitaCodigosDe<SituacaoDaPresenca>] string? Situacao,
    Guid? MotivoId = null)
{
    public override string ToString() => nameof(PresencaNaSessaoRequest);
}
