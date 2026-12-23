namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;

/// <summary>O que o comprovante mostra do formulário: as respostas por seção, os dados apurados, os termos e os documentos.</summary>
internal static class FormularioDoComprovante
{
    /// <param name="dados">Os dados dos formulários a que o comprovante se refere, na versão dele.</param>
    /// <param name="gruposDosDocumentos">Os grupos por que os documentos podem se repetir.</param>
    public static FormularioNoComprovanteDto De(
        ComprovanteLido lido, DadosDaVersao dados, IReadOnlyList<GrupoDoProcesso> gruposDosDocumentos) => new()
        {
            Secoes = ItensDoComprovante.Secoes(lido, dados),
            Derivados = ItensDoComprovante.Derivados(lido, dados),
            TermosAceitos = TermosEDocumentosDoComprovante.Termos(lido),
            Documentos = TermosEDocumentosDoComprovante.Documentos(lido, gruposDosDocumentos),
        };
}
