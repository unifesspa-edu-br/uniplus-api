namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ModelosDasExigenciasAoCongelar
{
    internal static IReadOnlyDictionary<Guid, ModeloDaExigencia> Montar(
        IReadOnlyCollection<DocumentoExigido> exigencias, IReadOnlyList<ModeloDeDocumentoAtivoView> modelos)
    {
        Dictionary<Guid, ModeloDeDocumentoAtivoView> porTipo = modelos.ToDictionary(m => m.TipoDocumentoId);
        return exigencias.Where(e => porTipo.ContainsKey(e.TipoDocumentoOrigemId))
            .ToDictionary(e => e.Id, e => Converter(porTipo[e.TipoDocumentoOrigemId]));
    }

    private static ModeloDaExigencia Converter(ModeloDeDocumentoAtivoView modelo) =>
        new(modelo.Id, modelo.Nome, [.. modelo.Arquivos.Select(a =>
            new ArquivoDoModeloDaExigencia(a.Formato, a.TamanhoBytes, a.HashSha256, a.ChaveNoAcervoPublico))]);
}
