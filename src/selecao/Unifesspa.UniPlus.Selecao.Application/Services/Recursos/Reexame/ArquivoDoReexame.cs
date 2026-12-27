namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Um arquivo verificado do reexame, com o número que a pessoa vê no recurso.</summary>
internal sealed record ArquivoDoReexame(ArquivoDaApresentacao Arquivo, string Rotulo)
{
    internal static ArquivoDoReexame De(ReexameLido lido, DocumentoDoReexame documento, Guid arquivoId)
    {
        ArquivoDaApresentacao arquivo = lido.ArquivosDe(documento).Single(reenviado => reenviado.Arquivo.Id == arquivoId).Arquivo;

        return new(arquivo, lido.RotuloDe(arquivo));
    }
}
