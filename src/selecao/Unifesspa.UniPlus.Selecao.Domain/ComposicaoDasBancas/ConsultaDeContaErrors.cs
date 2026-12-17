namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Os erros da consulta de conta pelo CPF. Nenhuma mensagem repete o CPF informado.</summary>
public static class ConsultaDeContaErrors
{
    public static DomainError ContaNaoEncontrada() => new(
        ConsultaDeContaErrorCodes.ContaNaoEncontrada,
        "Peça à pessoa que acesse o Uni+ e tente novamente. Se ela já acessou e a conta continuar indisponível, procure o suporte institucional.");

    public static DomainError LimiteDeConsultasExcedido() => new(
        ConsultaDeContaErrorCodes.LimiteDeConsultasExcedido,
        "Você atingiu o limite de consultas de conta deste período. Aguarde o prazo informado na resposta e tente novamente.");
}
