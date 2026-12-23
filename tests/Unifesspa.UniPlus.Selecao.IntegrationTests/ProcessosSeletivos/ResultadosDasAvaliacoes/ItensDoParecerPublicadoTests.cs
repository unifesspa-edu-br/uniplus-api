namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ResultadosDasAvaliacoes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

public sealed class ItensDoParecerPublicadoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Listar_ParecerPublicado_DevolveCadaDocumentoComADecisaoDecifrada()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        await using ServiceProvider servicos = CadastroComParecerDeTeste.ServicosComCifra();
        CifradorDoParecer cifrador = new(
            servicos.GetRequiredService<IUniPlusEncryptionService>(), servicos.GetRequiredService<IUniPlusBlindIndexService>());
        ParecerDaBanca parecer = await cadastro.ConcluirComDecisoesEGravarAsync(NaoAceito, cifrador);
        await PublicarAsync(cenario, cadastro);

        IReadOnlyList<ItemDoParecerPublicado> lidos = await ListarAsync(parecer.Id, cifrador);

        lidos.Should().HaveCount(2).And.BeEquivalentTo(parecer.Itens.Select(
            item => new ItemDoParecerPublicado(item.ExigenciaId, item.OcorrenciaId, NaoAceito(item.Id))));
    }

    [Fact]
    public async Task Listar_ParecerSemResultadoPublicado_DevolveVazio()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        await using ServiceProvider servicos = CadastroComParecerDeTeste.ServicosComCifra();
        CifradorDoParecer cifrador = new(
            servicos.GetRequiredService<IUniPlusEncryptionService>(), servicos.GetRequiredService<IUniPlusBlindIndexService>());
        ParecerDaBanca parecer = await cadastro.ConcluirComDecisoesEGravarAsync(NaoAceito, cifrador);

        (await ListarAsync(parecer.Id, cifrador)).Should().BeEmpty();
    }

    private static ConteudoDoItemDoParecer NaoAceito(Guid itemDoParecerId) => new(itemDoParecerId, ResultadoDoItemDoParecer.NaoAceito,
        itemDoParecerId, ["9.14"], "A declaração não está assinada.", ArquivosAnalisados.De([new string('a', 64)]))
    {
        DataDeEmissao = null,
        DataDeVencimento = null,
    };

    private static async Task PublicarAsync(CenarioDeDesignacaoParaAutorizacao cenario, CadastroComParecerDeTeste cadastro)
    {
        PublicacaoDoPreliminarDeTeste publicacao = await PublicacaoDoPreliminarDeTeste.DaAvaliacaoAsync(cenario, cadastro.Avaliacao);
        AtoDoProcesso ato = publicacao.Preliminar();
        await PublicacaoDoPreliminarDeTeste.GravarAsync(cenario, ato, ResultadoDaAvaliacao.DoParecerVigente(ato.Id, cadastro.Avaliacao.Id, cadastro.Avaliacao.ParecerVigenteId!.Value));
    }

    private async Task<IReadOnlyList<ItemDoParecerPublicado>> ListarAsync(Guid parecerId, ICifradorDoParecer cifrador)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<ItemDoParecerPublicado> lidos = await new ItensDoParecerPublicado(contexto, cifrador)
            .ListarAsync(parecerId, CancellationToken.None);
        contexto.ChangeTracker.Entries().Should().BeEmpty();
        return lidos;
    }
}
