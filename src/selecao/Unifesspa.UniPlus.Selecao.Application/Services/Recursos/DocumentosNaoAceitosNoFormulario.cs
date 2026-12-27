namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.ParecerDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>A lista dos documentos não aceitos como a tela do recurso a mostra: o motivo, a pessoa e os arquivos já enviados.</summary>
public sealed class DocumentosNaoAceitosNoFormulario(
    DocumentosAReenviarDaPessoa aReenviar, IMotivoDeDecisaoDoProcessoRepository motivos, IntegrantesDaFamiliaNaChamada integrantes)
{
    internal async Task<IReadOnlyList<DocumentoNaoAceitoNoRecursoDto>> ListarAsync(
        ResultadoRecorrivel resultado, Guid inscricaoId, IReadOnlyList<DocumentoDoRecursoDto> arquivos, CancellationToken cancellationToken)
    {
        DocumentosRecusados recusados = await aReenviar.ListarAsync(resultado, inscricaoId, cancellationToken).ConfigureAwait(false);
        if (recusados.Documentos.Count == 0)
        {
            return [];
        }

        Descricoes descricoes = await DescricoesAsync(resultado, inscricaoId, recusados, cancellationToken).ConfigureAwait(false);
        ILookup<(Guid, string?), DocumentoDoRecursoDto> porDocumento = arquivos.ToLookup(static arquivo => (arquivo.ExigenciaId, arquivo.OcorrenciaId));

        return [.. recusados.Documentos.Select(recusado => Projetar(recusado, descricoes, porDocumento))];
    }

    private async Task<Descricoes> DescricoesAsync(
        ResultadoRecorrivel resultado, Guid inscricaoId, DocumentosRecusados recusados, CancellationToken cancellationToken)
    {
        ConfiguracaoVigente versao = recusados.VersaoDaChamada!;
        IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao = await motivos.ListarDaVersaoPublicadaAsync(
            resultado.Ato.ProcessoSeletivoId, versao.NumeroDaVersao, cancellationToken).ConfigureAwait(false) ?? [];
        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> titulos = await integrantes
            .TitulosDosAsync(resultado, inscricaoId, recusados, VisaoDoComprovante.Titular, cancellationToken).ConfigureAwait(false);

        // Há documento recusado, logo o resultado tem análise documental.
        LugarDaDecisao lugar = LugarDaDecisaoDasBancas
            .Do(resultado.Envelope.Configuracao, resultado.Recurso, TipoMotivoDeDecisao.AnaliseDocumental)!.Lugar;

        return new(versao.VersaoConfiguracaoId, daVersao, lugar, titulos);
    }

    private static DocumentoNaoAceitoNoRecursoDto Projetar(
        DocumentoRecusadoDaPessoa recusado, Descricoes descricoes, ILookup<(Guid, string?), DocumentoDoRecursoDto> arquivos)
    {
        (Guid exigencia, string? ocorrencia) = (recusado.Documento.ExigenciaId, recusado.Documento.OcorrenciaId);

        return new(
            CodigoComRotulo<TipoMotivoDeDecisao>.De(TipoMotivoDeDecisao.AnaliseDocumental), exigencia, ocorrencia,
            recusado.Documento.NomeDoDocumento, IntegrantesDaFamiliaNaChamada.TituloDoDocumento(recusado, descricoes.Titulos),
            descricoes.Motivo(recusado.Documento.MotivoId), recusado.Documento.Texto, recusado.Documento.ItensDoEdital,
            [.. recusado.Documento.FormatosAceitos.Select(CodigoComRotulo<FormatoPermitido>.De)],
            recusado.Documento.TamanhoMaximoBytes, [.. arquivos[(exigencia, ocorrencia)]]);
    }

    private sealed record Descricoes(
        Guid VersaoId, IReadOnlyList<MotivoDeDecisaoDoProcesso> Motivos, LugarDaDecisao Lugar,
        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> Titulos)
    {
        internal MotivoDoParecerNoResultadoDto? Motivo(Guid? motivoId)
        {
            if (motivoId is null)
            {
                return null;
            }

            MotivoDeDecisaoDoProcesso motivo = Motivos.Escolhido(motivoId.Value, TipoMotivoDeDecisao.AnaliseDocumental, Lugar)
                ?? throw DadoAusenteNaVersao.Erro(VersaoId, "o motivo do documento");

            return new(motivo.Codigo.Valor, motivo.Descricao);
        }
    }
}
