namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.RolDeRegras;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

public sealed class NomeDaOrdemDeAlocacaoTests
{
    [Theory(DisplayName = "Cada versão da ordem de alocação tem o nome do que faz com a vaga que sobra")]
    [InlineData("v1", "Remanejamento antes da 2ª opção")]
    [InlineData("v2", "2ª opção antes do remanejamento")]
    public async Task Handle_OrdemDeAlocacao_NomeiaPelaVersao(string versao, string nome)
    {
        RegraCatalogo regra = RegraCatalogoSeed.Itens.Single(item => item.Codigo == "ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA" && item.Versao == versao).ParaRegraDoCatalogo();
        IRegraCatalogoReader reader = Substitute.For<IRegraCatalogoReader>();
        reader.ObterAsync(regra.Codigo, versao, Arg.Any<CancellationToken>()).Returns(regra);

        Result<RegraCatalogoDto> resultado = await ObterRegraCatalogoQueryHandler.Handle(new ObterRegraCatalogoQuery(regra.Codigo, versao), reader, CancellationToken.None);

        resultado.Value!.Rotulo.Should().Be(nome);
    }
}
