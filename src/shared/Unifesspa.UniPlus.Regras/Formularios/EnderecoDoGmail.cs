namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// O endereço informado para o convite da sala da banca por videoconferência é do Gmail (UNI-REQ-0667). A
/// exigência é do dado, reconhecido pelo código, e não restrição que o administrador declara no item: vale
/// também para o processo já publicado com o dado no formato de e-mail, sem mudar o documento dele.
/// </summary>
public sealed record EnderecoDoGmail : RestricaoValor
{
    public const string CodigoDoDado = "EMAIL_GOOGLE_BANCA";

    private const string Dominio = "@gmail.com";

    // O maior endereço que o correio eletrônico entrega (RFC 5321).
    private const int TamanhoMaximo = 254;

    public override TipoRestricaoValor Tipo => TipoRestricaoValor.FormatoTexto;

    public override Ternario Avaliar(JsonElement resposta, ContextoDaResposta contexto) =>
        ComoTernario(resposta.ValueKind == JsonValueKind.String && Ler(resposta.GetString()) is not null);

    /// <summary>O endereço do Gmail lido do texto, ou nulo quando o texto não é um.</summary>
    public static Email? Ler(string? texto) =>
        Email.Criar(texto) is { IsSuccess: true } email && email.Value!.Valor.EndsWith(Dominio, StringComparison.Ordinal)
            && email.Value.Valor.Length <= TamanhoMaximo
            ? email.Value
            : null;
}
