namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

/// <summary>Os parâmetros das entrevistas de uma análise, que substituem os atuais.</summary>
/// <param name="DuracaoEmMinutos">Quantos minutos dura cada entrevista, a partir de 1; obrigatório.</param>
/// <param name="ToleranciaDeAtrasoDaPessoaCandidataEmMinutos">
/// Quantos minutos se espera pela pessoa candidata antes de indicar a falta, a partir de zero; omitido ou nulo, apaga o que havia.
/// </param>
/// <param name="ToleranciaDeAtrasoDaBancaEmMinutos">
/// Quantos minutos se espera pela banca antes de se poder remarcar a entrevista, a partir de zero; omitido ou nulo, apaga o que
/// havia.
/// </param>
/// <param name="AntecedenciaMinimaDeAvisoEmHoras">
/// O tempo mínimo entre o aviso e a nova entrevista, em horas seguidas, inclusive à noite e no fim de semana, em número inteiro a
/// partir de zero; omitido ou nulo, apaga o que havia, e sem ele nenhuma antecedência é exigida.
/// </param>
/// <param name="DiscussaoGravada">Se a discussão é gravada; omitido ou nulo, apaga a escolha, e a discussão é gravada.</param>
public sealed record DefinirParametrosDaEntrevistaRequest(
    int? DuracaoEmMinutos, int? ToleranciaDeAtrasoDaPessoaCandidataEmMinutos, int? ToleranciaDeAtrasoDaBancaEmMinutos,
    int? AntecedenciaMinimaDeAvisoEmHoras, bool? DiscussaoGravada);
