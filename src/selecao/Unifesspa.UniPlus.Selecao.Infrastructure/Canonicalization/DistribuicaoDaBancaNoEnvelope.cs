namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>Escreve o limite de cadastros por avaliador, a forma de atribuição e o critério de atribuição do recurso da banca; o que ela não declara leva null.</summary>
internal static class DistribuicaoDaBancaNoEnvelope
{
    internal const string ChaveDoCriterio = "criterioDeAtribuicaoDoRecurso";

    internal static void Escrever(JsonObject banca, DistribuicaoDosCadastrosDaBanca distribuicao)
    {
        banca["limiteDeCadastrosPorAvaliador"] = distribuicao.LimiteDeCadastrosPorAvaliador;
        banca["formaDeAtribuicaoAosAvaliadores"] = distribuicao.FormaDeAtribuicaoAosAvaliadores?.Codigo();
        ContextoDosRotulos.Acrescentar(banca, "formaDeAtribuicaoAosAvaliadores", distribuicao.FormaDeAtribuicaoAosAvaliadores);
        banca[ChaveDoCriterio] = distribuicao.CriterioDeAtribuicaoDoRecurso?.Codigo();
        ContextoDosRotulos.Acrescentar(banca, ChaveDoCriterio, distribuicao.CriterioDeAtribuicaoDoRecurso);
    }
}
