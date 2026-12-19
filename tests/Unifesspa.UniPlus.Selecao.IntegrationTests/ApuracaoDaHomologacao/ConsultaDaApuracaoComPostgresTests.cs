namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ConsultaDaApuracaoComPostgresTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_InscricaoEnviada_RetornaIdentificadorETotal()
    {
        ProcessoDoEnemPublicadoDeTeste.Publicado processo = await ProcessoDoEnemPublicadoDeTeste.SemearEPublicarAsync(fixture);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        AtoAutorizadoDaBanca ato = await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(servicos, processo.ProcessoId);
        Guid inscricao = await InscreverAsync(servicos, processo, ato.VersaoConfiguracaoId);
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> resultado = await ConsultarAsync(servicos, processo.ProcessoId, ato);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Total.Should().Be(1);
        resultado.Value.Itens.Should().ContainSingle().Which.InscricaoId.Should().Be(inscricao);
        resultado.Value.VersaoRegenteId.Should().Be(ato.VersaoConfiguracaoId);
    }

    private static Task<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>> ConsultarAsync(
        IServiceProvider servicos, Guid processo, AtoAutorizadoDaBanca ato)
    {
        ConsultarApuracaoDaHomologacaoQuery pedido = new(new(processo, ato.Fase.FaseId, ato.Vinculos.BancaId, ato,
            new(SugestaoPedida.Todas, SituacaoDoParecerPedida.Todas, null), new PedidoDaPaginaDaApuracao(null, null, 3, PaginationDirection.Next)));
        return ConsultaDeTeste.ConsultarAsync(servicos, pedido);
    }

    private static async Task<Guid> InscreverAsync(IServiceProvider servicos, ProcessoDoEnemPublicadoDeTeste.Publicado processo, Guid versao)
    {
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(banco,
            servicos.GetRequiredService<IUniPlusEncryptionService>(), servicos.GetRequiredService<IUniPlusBlindIndexService>(),
            new(processo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, ProcessoDoEnemPublicadoDeTeste.Edicao)
            { VersaoFormularioId = versao, OfertaCursoId = processo.OfertaTecnologicaId, Nome = PersonasDeTeste.Candidatas[0].Nome });
        await ComprovanteDeTeste.InserirAsync(banco, [inscricao]);
        return inscricao;
    }
}
