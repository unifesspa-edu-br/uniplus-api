namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os termos aceitos e as exigências documentais do comprovante, com o texto pronto: o nome do termo é o da versão da
/// inscrição, e a situação do documento sai por extenso.
/// </summary>
internal static class TermosEDocumentosDoComprovante
{
    public static IReadOnlyList<TermoAceitoDoComprovanteDto> Termos(ComprovanteLido lido) =>
        Termos(lido.Envelope.Configuracao.Coleta, lido.Comprovante.Aceites);

    /// <summary>Os termos aceitos, com o nome que a versão lhes deu.</summary>
    public static IReadOnlyList<TermoAceitoDoComprovanteDto> Termos(ColetaDeclarada coleta, IReadOnlyList<AceiteDeTermo> aceites)
    {
        Dictionary<TermoNoFormulario, string> nomes = NomesDosTermos(coleta);

        return [.. aceites.Select(a => new TermoAceitoDoComprovanteDto(
            a.FormularioCodigo, a.Codigo, nomes.GetValueOrDefault(new TermoNoFormulario(a.FormularioCodigo, a.Codigo), a.Codigo), a.VersaoId, a.HashVersao))];
    }

    private static Dictionary<TermoNoFormulario, string> NomesDosTermos(ColetaDeclarada coleta)
    {
        Dictionary<TermoNoFormulario, string> nomes = [];
        foreach (FormularioProcesso formulario in coleta.Formularios)
        {
            foreach (TermoExigidoFormulario termo in coleta.TermosExigidos.Where(t => t.FormularioId == formulario.Id))
            {
                nomes.TryAdd(new TermoNoFormulario(formulario.Codigo.Valor, termo.Codigo), termo.Nome);
            }
        }

        return nomes;
    }

    /// <param name="grupos">Os grupos por que as exigências podem se repetir, que dão o título de cada pessoa.</param>
    public static IReadOnlyList<DocumentoDoComprovanteDto> Documentos(ComprovanteLido lido, IReadOnlyList<GrupoDoProcesso> grupos)
    {
        Dictionary<(string Grupo, string OcorrenciaId), string> integrantes = TitulosDasOcorrencias.Dos(grupos, lido);
        RegrasDeComprovacaoDaVersao regras = RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(lido.Envelope.Configuracao.Exigencias.RegrasDeComprovacao);
        bool daConvocacao = lido.Comprovante.ConvocacaoId is not null;

        return [.. lido.Comprovante.Documentos.Select(d => Documento(d, Integrante(d, regras, integrantes), daConvocacao))];
    }

    // O comprovante grava a pessoa sem o grupo dela: quem diz o grupo é a exigência, na versão do comprovante.
    private static string? Integrante(DocumentoDoComprovante documento, RegrasDeComprovacaoDaVersao regras,
        Dictionary<(string Grupo, string OcorrenciaId), string> integrantes) =>
        documento.OcorrenciaId is { } ocorrencia && ExigenciaDaInscricao.Localizar(regras, documento.ExigenciaId)?.GrupoRepetido is { } grupo
            ? integrantes.GetValueOrDefault((grupo, ocorrencia))
            : null;

    private static DocumentoDoComprovanteDto Documento(DocumentoDoComprovante documento, string? integrante, bool daConvocacao) =>
        new(
            documento.Nome,
            integrante,
            documento.Obrigatorio,
            RotuloDaSituacao(documento.Situacao, daConvocacao),
            documento.ConsequenciaDoDescumprimento,
            [.. documento.Arquivos.Select(static a => new ArquivoDoComprovanteDto(a.HashSha256, a.TamanhoBytes, a.Formato))]);

    // Na inscrição, o que falta é sempre uma resposta da pessoa. Na convocação, pode ser também o vínculo não verificado.
    private static string RotuloDaSituacao(string codigo, bool daConvocacao) => codigo switch
    {
        DocumentosDoComprovante.SituacaoDispensada => "Dispensado",
        DocumentosDoComprovante.SituacaoNaoEnviada => "Não enviado",
        _ => RotuloDaSituacaoAvaliada(codigo, daConvocacao),
    };

    private static string RotuloDaSituacaoAvaliada(string codigo, bool daConvocacao) => CatalogoDe<SituacaoDoDocumento>.TentarObter(codigo, out SituacaoDoDocumento situacao) ? situacao switch
    {
        SituacaoDoDocumento.Satisfeita => "Enviado",
        SituacaoDoDocumento.Pendente => "Pendente",
        SituacaoDoDocumento.PodeSerExigido when daConvocacao => "Pode ser exigido; faltava um dado para decidir",
        SituacaoDoDocumento.PodeSerExigido => "Pode ser exigido, conforme as respostas",
        SituacaoDoDocumento.DependeDeFasePosterior => "Pode ser exigido, conforme uma fase posterior do processo",
        _ => throw new InvalidOperationException("Situação do documento inválida no comprovante."),
    } : "A confirmar";
}
