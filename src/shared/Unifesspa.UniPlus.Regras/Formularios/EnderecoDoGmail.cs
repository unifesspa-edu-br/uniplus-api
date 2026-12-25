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

    public override TipoRestricaoValor Tipo => TipoRestricaoValor.FormatoTexto;

    public override Ternario Avaliar(JsonElement resposta, ContextoDaResposta contexto) =>
        ComoTernario(resposta.ValueKind == JsonValueKind.String
            && Email.Criar(resposta.GetString()) is { IsSuccess: true } email
            && email.Value!.Valor.EndsWith(Dominio, StringComparison.Ordinal));
}
