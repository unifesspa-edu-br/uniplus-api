namespace Unifesspa.UniPlus.Selecao.Application.Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Projeção <c>DocumentoAPublicar</c> → <c>DocumentoAPublicarDto</c>. Ponto único de
/// travessia entre a entidade e o contrato: os endereços de storage da entidade
/// não têm para onde ir no DTO, então nenhum caminho de leitura pode vazá-los
/// por descuido de projeção manual.
/// </summary>
public static class DocumentoAPublicarMapping
{
    public static AssinadoDoResultadoDto ToAssinadoDoResultadoDto(DocumentoAPublicar assinado)
    {
        ArgumentNullException.ThrowIfNull(assinado);

        return new(assinado.Id, CodigoComRotulo<StatusArquivoEnviado>.De(assinado.Situacao), assinado.MotivoDaRecusa?.Codigo(), assinado.Mensagem,
            assinado.CreatedAt, assinado.ConfirmadoEm);
    }

    public static DocumentoAPublicarDto ToDto(DocumentoAPublicar documento)
    {
        ArgumentNullException.ThrowIfNull(documento);

        return AcrescentarResultado(documento, CriarDto(documento));
    }

    private static DocumentoAPublicarDto CriarDto(DocumentoAPublicar documento) => new()
    {
        Id = documento.Id,
        ProcessoSeletivoId = documento.ProcessoSeletivoId,
        Finalidade = CodigoComRotulo<FinalidadeDoDocumento>.De(documento.Finalidade),
        FaseId = documento.FaseId,
        NomeArquivo = documento.NomeArquivo,
        TipoDeMidia = documento.TipoDeMidia,
        Status = CodigoComRotulo<StatusArquivoEnviado>.De(documento.Situacao),
        CriadoEm = documento.CreatedAt,
        ExpiraEm = documento.ExpiraEm,
        TamanhoBytes = documento.TamanhoBytes,
        HashSha256 = documento.HashSha256,
        ConfirmadoEm = documento.ConfirmadoEm,
    };

    private static DocumentoAPublicarDto AcrescentarResultado(DocumentoAPublicar documento, DocumentoAPublicarDto dto) =>
        dto with
        {
            MotivoDaRecusa = documento.MotivoDaRecusa?.Codigo(),
            Mensagem = documento.Mensagem,
        };
}
