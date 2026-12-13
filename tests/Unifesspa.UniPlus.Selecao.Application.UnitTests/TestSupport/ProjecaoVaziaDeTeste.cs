namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Text.Json.Nodes;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A projeção da versão publicada que devolve um documento sem conteúdo.</summary>
internal static class ProjecaoVaziaDeTeste
{
    internal static IProjecaoDaVersaoPublicada Criar()
    {
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success(new JsonObject()));
        return projecao;
    }
}
