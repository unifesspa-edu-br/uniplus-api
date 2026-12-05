namespace Unifesspa.UniPlus.Configuracao.Domain.Services;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

internal static class ConferenciaDosDadosCalculadosNaInscricao
{
    internal static IEnumerable<FieldError> Conferir(ConteudoDoModelo conteudo, DadosCalculadosDoCatalogo calculados) =>
        conteudo.DadosCitados().Distinct(StringComparer.Ordinal)
            .Select(calculados.Buscar)
            .OfType<DadoCalculadoDoCatalogo>()
            .Where(dado => !calculados.ConhecidoNaInscricao(dado.Codigo))
            .Select(Recusa);

    private static FieldError Recusa(DadoCalculadoDoCatalogo dado) => new(
        string.Empty,
        new DomainError(ModeloFormularioErrorCodes.DadoConhecidoDepoisDaInscricao,
            $"O dado '{dado.Nome}' só fica conhecido depois da inscrição e não pode ser citado em regra do modelo de inscrição."),
        dado.Codigo);
}
