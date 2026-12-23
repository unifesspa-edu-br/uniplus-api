namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Um comprovante emitido, com o titular, a versão que dá o texto a ele e a visão de quem lê. As respostas já vêm como essa
/// visão as recebe.
/// </summary>
internal sealed record ComprovanteLido(
    Inscricao Inscricao, ComprovanteInscricao Comprovante, EnvelopeReidratado Envelope, VisaoDoComprovante Visao)
{
    public IReadOnlyDictionary<string, JsonElement> Respostas { get; } = Visao == VisaoDoComprovante.Titular
        ? Comprovante.TodasAsRespostas()
        : Comprovante.RespostasDaUnidade();
}
