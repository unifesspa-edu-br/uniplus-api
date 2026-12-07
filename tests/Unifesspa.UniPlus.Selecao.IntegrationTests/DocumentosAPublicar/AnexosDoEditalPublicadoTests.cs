namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

public sealed class AnexosDoEditalPublicadoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Definir_ProcessoPublicado_Recusa()
    {
        ProcessoSeletivoPublicacaoSeeder.Resultado publicado = await ProcessoSeletivoPublicacaoSeeder.PublicarAsync(fixture, "Processo fictício");
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        IOptions<TravaDoProcessoOptions> opcoes = Options.Create(new TravaDoProcessoOptions());
        Result<AnexosDoEditalResult> resultado = await DefinirAnexosDoEditalCommandHandler.Handle(new(publicado.ProcessoId, []),
            new RascunhoDeProcessoSeletivoRepository(contexto, opcoes), new ProcessoSeletivoRepository(contexto, TimeProvider.System, opcoes),
            new DocumentoAPublicarRepository(contexto), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.MutacaoPosPublicacaoBloqueada");
    }
}
