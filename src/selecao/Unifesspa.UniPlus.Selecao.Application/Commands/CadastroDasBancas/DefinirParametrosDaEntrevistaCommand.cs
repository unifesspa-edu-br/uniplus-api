namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Define os parâmetros das entrevistas de uma análise; o que não é informado se apaga.</summary>
/// <param name="Lugar">A análise.</param>
/// <param name="DuracaoEmMinutos">Quantos minutos dura cada entrevista; nulo quando não foi informado.</param>
/// <param name="ToleranciaDeAtrasoDaPessoaCandidataEmMinutos">Os minutos de atraso que se toleram da pessoa candidata; nulo quando não há tolerância.</param>
/// <param name="ToleranciaDeAtrasoDaBancaEmMinutos">Os minutos de atraso que se toleram da banca; nulo quando não há tolerância.</param>
/// <param name="AntecedenciaMinimaDeAvisoEmHoras">A antecedência mínima do aviso, em horas inteiras; nula quando não há mínimo definido.</param>
/// <param name="DiscussaoGravada">A escolha sobre a gravação da discussão; nula quando não definida.</param>
/// <param name="Precondicao">A revisão que a unidade leu antes de mudar.</param>
public sealed record DefinirParametrosDaEntrevistaCommand(
    LugarDaAnalise Lugar, int? DuracaoEmMinutos, int? ToleranciaDeAtrasoDaPessoaCandidataEmMinutos, int? ToleranciaDeAtrasoDaBancaEmMinutos,
    int? AntecedenciaMinimaDeAvisoEmHoras, bool? DiscussaoGravada,
    PrecondicaoIfMatch Precondicao) : ICommand<Result<RevisaoDoRegistro>>;
