namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using DTOs;

using Kernel.Results;

/// <summary>Os documentos que o edital exige na fase da chamada, diante das respostas avaliadas.</summary>
internal static class DocumentosDaConvocacao
{
    public static Result<DocumentosDaInscricaoDto> Projetar(
        FormularioDeUmaConvocacao pedido, AvaliacaoDaConvocacao avaliacao, IEnderecoNoAcervoPublico acervo)
    {
        Result<AvaliacaoDaInscricaoDto> projetada = ProjecaoDaAvaliacaoDaInscricao.Projetar(
            avaliacao.Resultado, avaliacao.Contexto, acervo,
            ArquivosDaInscricao.Nenhum(pedido.Inscricao), pedido.Pedido.Formulario.FaseId);
        return projetada.IsFailure
            ? Result<DocumentosDaInscricaoDto>.Failure(projetada.Error!)
            : Result<DocumentosDaInscricaoDto>.Success(projetada.Value!.Documentos);
    }
}
