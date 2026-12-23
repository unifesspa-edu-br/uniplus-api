namespace Unifesspa.UniPlus.Testes.Compartilhado;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A exigência de documento de uma etapa, com a classe do documento e as condições que o teste declarar.</summary>
internal static class ExigenciaDaEtapaDeTeste
{
    /// <summary>Cada condição é uma alternativa: basta uma se cumprir para a exigência se aplicar. Sem condição, ela vale para todos.</summary>
    internal static RegraDeComprovacao Exigir(Guid? etapaId, ClassificacaoDeProtecao documento, params (string Dado, object Valor)[] alternativas) =>
        PorMembro(null, etapaId, documento, alternativas);

    /// <summary>A mesma exigência, repetida para cada membro do grupo informado.</summary>
    internal static RegraDeComprovacao PorMembro(
        string? grupo, Guid? etapaId, ClassificacaoDeProtecao documento, params (string Dado, object Valor)[] alternativas)
    {
        DocumentoExigidoDeTeste exigencia = DocumentoExigidoDeTeste.Novo().NaEtapa(etapaId).ComProtecao(ProtecaoDoDocumentoDeTeste.De(documento));
        if (alternativas.Length > 0) exigencia = exigencia.Condicional([.. alternativas.Select(Condicao)]);
        return RegraDeComprovacao.CriarRegraDeDocumento(exigencia.Criar().Value!, 0, grupoDoFormularioParaRepeticao: grupo).Value!;
    }

    private static CondicaoGatilho Condicao((string Dado, object Valor) alternativa, int clausula) =>
        CondicaoGatilho.Criar(clausula, alternativa.Dado, Operador.Igual, JsonSerializer.SerializeToElement(alternativa.Valor)).Value!;
}
