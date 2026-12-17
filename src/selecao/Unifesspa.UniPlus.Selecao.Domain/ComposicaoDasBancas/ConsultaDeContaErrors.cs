namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Os erros da consulta de conta pelo CPF. Nenhuma mensagem repete o CPF informado nem trecho do corpo recebido. As três
/// recusas do corpo usam os códigos de requisição inválida do Kernel, que a resposta traduz em 400.
/// </summary>
public static class ConsultaDeContaErrors
{
    public static DomainError ContaNaoEncontrada() => new(
        ConsultaDeContaErrorCodes.ContaNaoEncontrada,
        "Peça à pessoa que acesse o Uni+ e tente novamente. Se ela já acessou e a conta continuar indisponível, procure o suporte institucional.");

    public static DomainError LimiteDeConsultasExcedido() => new(
        ConsultaDeContaErrorCodes.LimiteDeConsultasExcedido,
        "Você atingiu o limite de consultas de conta deste período. Aguarde o prazo informado na resposta e tente novamente.");

    public static DomainError CorpoAusente() => new(
        InvalidRequestErrorCodes.MissingBody,
        "A requisição não traz corpo. Envie um documento JSON com o campo cpf.");

    public static DomainError CorpoIlegivel() => new(
        InvalidRequestErrorCodes.Malformed,
        "O corpo da requisição não pôde ser lido como documento JSON.");

    public static DomainError CorpoComTipoIncorreto() => new(
        InvalidRequestErrorCodes.InvalidValue,
        "O corpo da requisição traz valor que não corresponde ao tipo esperado: o campo cpf é um texto.");
}
