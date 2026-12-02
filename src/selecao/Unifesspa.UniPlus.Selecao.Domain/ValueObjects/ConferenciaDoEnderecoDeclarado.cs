namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ConferenciaDoEnderecoDeclarado
{
    internal static IEnumerable<FieldError> Conferir(IReadOnlyDictionary<string, JsonElement> respostas, RespostasAdmitidas admitidas, bool envio) =>
        admitidas.Definicoes.Where(d => d.Value.Tipo == TipoDoValorDeResposta.Endereco && respostas.ContainsKey(d.Key))
            .SelectMany(d => RecusasDoEnderecoDeclarado(d.Key, respostas[d.Key], envio));

    private static IEnumerable<FieldError> RecusasDoEnderecoDeclarado(string codigo, JsonElement valor, bool envio)
    {
        if (!EnderecoDeclarado.TentarLer(valor, out EnderecoDeclarado endereco) || endereco.EmBranco) return [];
        return RecusasDoCep(codigo, endereco).Concat(RecusasDoComplemento(codigo, endereco))
            .Concat(envio ? RecusasDoEnderecoNoEnvio(codigo, endereco) : []);
    }

    private static IEnumerable<FieldError> RecusasDoEnderecoNoEnvio(string codigo, EnderecoDeclarado endereco)
    {
        if (string.IsNullOrWhiteSpace(endereco.Logradouro))
            yield return new FieldError(codigo + "." + EnderecoDeclarado.ComponenteLogradouro, new DomainError(InscricaoErrorCodes.EnderecoLogradouroObrigatorio,
                "Informe o logradouro (rua, avenida ou similar) do seu endereço."));
        if (string.IsNullOrWhiteSpace(endereco.Bairro))
            yield return new FieldError(codigo + "." + EnderecoDeclarado.ComponenteBairro, new DomainError(InscricaoErrorCodes.EnderecoBairroObrigatorio,
                "Informe o bairro do seu endereço."));
    }

    private static IEnumerable<FieldError> RecusasDoCep(string codigo, EnderecoDeclarado endereco) =>
        endereco.CepSomenteDigitos is null ? [new FieldError(codigo, new DomainError(InscricaoErrorCodes.EnderecoSemCep,
            "Informe o CEP do seu endereço, com 8 dígitos. Se você não sabe o CEP, consulte a busca dos Correios; se o seu bairro não tem CEP próprio, use o CEP geral da sua cidade e descreva o endereço real no complemento."))] : [];

    private static IEnumerable<FieldError> RecusasDoComplemento(string codigo, EnderecoDeclarado endereco) =>
        endereco.Complemento is { Length: > EnderecoDeclarado.ComplementoMaxLength } ? [new FieldError(codigo, new DomainError(InscricaoErrorCodes.EnderecoComplementoLongo,
            $"O complemento aceita até {EnderecoDeclarado.ComplementoMaxLength} caracteres. Resuma a descrição do seu endereço."))] : [];

}
