namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GravacaoDasDecisoesTests
{
    [Fact]
    public async Task GravarAsync_DadosMudaram_DescartaESemAdicionarDecisao()
    {
        IGravacaoDosDadosCalculadosDoEnquadramento calculados = Substitute.For<IGravacaoDosDadosCalculadosDoEnquadramento>();
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        IDecisoesDaHomologacaoRepository decisoes = Substitute.For<IDecisoesDaHomologacaoRepository>();
        Guid id = Guid.NewGuid();
        DadoCalculadoAGravar dado = new(id, 1, "DADO", JsonSerializer.SerializeToElement(1), DateOnly.MinValue);
        calculados.GravarAsync(Arg.Any<IReadOnlyList<DadoCalculadoAGravar>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(new[] { id });
        GravacaoDasDecisoes servico = new(Substitute.For<ICifradorDeTextoSensivel>(), decisoes, calculados, Substitute.For<IUserContext>(), unidade);
        Result<ReciboDasDecisoesDto> resultado = await servico.GravarAsync(null!, null!, new([], new Dictionary<Guid, DecisaoVigenteDaInscricao>(), [dado], []), null!, DateTimeOffset.UtcNow, default);
        resultado.Error!.Code.Should().Be("uniplus.concorrencia.conflito");
        resultado.Error.Message.Should().NotContain(id.ToString());
        unidade.Received(1).DescartarAlteracoesNaoSalvas();
        decisoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }
}
