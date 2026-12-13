namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using static LeituraDoJsonDoDocumento;

/// <summary>
/// A forma da sessão e a liberação da declaração de participação como o documento da banca as escreve. Copia como foi escrito:
/// o bloco ausente é a banca sem a declaração, e quem confere forma, dados, data e marco é o domínio.
/// </summary>
internal static class DeclaracoesDaBancaLidas
{
    internal static SessaoDeclarada? Sessao(JsonObject banca) =>
        Objeto(banca, "formaDaSessao") is { } bloco
            ? new(Texto(bloco, "forma"), Texto(bloco, "local"), Texto(bloco, "enderecoInstitucional"))
            : null;

    internal static LiberacaoDeclarada? Liberacao(JsonObject banca) =>
        Objeto(Objeto(banca, "declaracaoDeParticipacao"), "liberacao") is { } bloco
            ? new(LeituraDaDataDeLiberacao.Ler(Texto(bloco, "data")), Marco(bloco))
            : null;

    // O marco ainda não é reconhecido: escrito com qualquer valor, ele chega ao domínio para ser recusado.
    private static string? Marco(JsonObject liberacao) =>
        liberacao["marco"] is { } marco ? Texto(liberacao, "marco") ?? marco.ToJsonString() : null;
}
