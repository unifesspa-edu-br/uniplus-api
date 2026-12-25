namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

public sealed class ParecerDaBancaGravacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Concluir_ParecerComItensEMarcacoes_GravaERelêIgual()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);

        ParecerDaBanca gravado = await cadastro.ConcluirEGravarAsync();

        ParecerDaBanca lido = await LerParecerAsync(gravado.Id);
        lido.Itens.Should().HaveCount(2);
        lido.ComprovantesConferidos.Should().BeEquivalentTo(cadastro.ComprovantesLidos);
        Retrato(lido).Should().Be(Retrato(gravado));
        (await LerAvaliacaoAsync(cadastro.Avaliacao.Id)).ParecerVigenteId.Should().Be(gravado.Id);
    }

    [Fact]
    public async Task Concluir_ListaComOMaximoDeItensEAsMaioresChaves_GravaERelêAsMarcacoes()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        string[] chaves = [.. DeclararLista(ItensDeConferenciaDaBanca.MaximoDeItens).Value!.Select(static item => item.Chave.Valor)];
        await using ServiceProvider servicos = ServicosComCifra();
        CifradorDoParecer cifrador = new(servicos.GetRequiredService<IUniPlusEncryptionService>());

        ParecerDaBanca gravado = await cadastro.ConcluirComListaEGravarAsync(chaves, cifrador);

        ParecerDaBanca lido = await LerParecerAsync(gravado.Id);
        ConteudoDasMarcacoes marcacoes = await cifrador.DecifrarMarcacoesAsync(lido.Id, lido.Marcacoes, CancellationToken.None);
        chaves.Should().HaveCount(200).And.OnlyContain(chave => chave.Length == ChaveLocal.ComprimentoMaximo);
        marcacoes.Marcacoes.Should().Equal(chaves.Select(static chave => new MarcacaoConferida(chave, RespostaDaConferencia.Atendido)));
    }

    // O parecer não limita a quantidade: a lista maior é recusada antes, quando a banca a declara.
    [Fact]
    public void DeclararLista_UmItemAcimaDoMaximo_Recusa() =>
        DeclararLista(ItensDeConferenciaDaBanca.MaximoDeItens + 1).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite);

    private static Result<IReadOnlyList<ItemDeConferencia>> DeclararLista(int quantidade) =>
        ItensDeConferenciaDaBanca.Resolver(
            [.. Enumerable.Range(1, quantidade).Select(static numero =>
                new ItemDeConferenciaDeclarado($"item_{numero}_".PadRight(ChaveLocal.ComprimentoMaximo, 'a'), "Verificar."))],
            "bancas[0]");

    private static ServiceProvider ServicosComCifra()
    {
        ServiceCollection servicos = new();
        servicos.AddLogging();
        servicos.AddUniPlusEncryption(configure: static opcoes =>
        {
            opcoes.Provider = "local";
            opcoes.LocalKey = Convert.ToBase64String(new byte[32]);
        });
        return servicos.BuildServiceProvider();
    }

    [Fact]
    public async Task Concluir_DepoisDeDevolvido_GravaOSegundoParecerQueSubstituiOPrimeiro()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        ParecerDaBanca primeiro = await cadastro.ConcluirEGravarAsync();
        DevolucaoDaAvaliacao devolucao = await cadastro.DevolverEGravarAsync();
        (await LerAvaliacaoAsync(cadastro.Avaliacao.Id)).ParecerVigenteId.Should().BeNull();

        ParecerDaBanca segundo = await cadastro.ConcluirEGravarAsync(primeiro);

        (await LerParecerAsync(segundo.Id)).Should().BeEquivalentTo(new { Numero = 2, ParecerSubstituidoId = (Guid?)primeiro.Id });
        Retrato(await LerParecerAsync(primeiro.Id)).Should().Be(Retrato(primeiro));
        (await LerAvaliacaoAsync(cadastro.Avaliacao.Id)).ParecerVigenteId.Should().Be(segundo.Id);
        await ConferirDevolucaoAsync(devolucao);
    }

    [Fact]
    public async Task Concluir_DuasConclusoesDoMesmoCadastro_RecusaASegunda()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        Guid primeiro = Guid.Empty;

        PostgresException recusa = await DisputaDeCadastrosDeTeste.DisputarAsync(fixture,
            async transacao => primeiro = await ConcluirNaTransacaoAsync(transacao, cadastro),
            transacao => RecusaDaConclusaoAsync(transacao, cadastro));

        recusa.ConstraintName.Should().Be("ux_pareceres_da_banca_avaliacao_numero");
        (await LerAvaliacaoAsync(cadastro.Avaliacao.Id)).ParecerVigenteId.Should().Be(primeiro);
    }

    [Fact]
    public async Task ContarDaDesignacao_CadastroConcluidoEDevolvido_ContaSoOsQueEstaoEmAnalise()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        await CadastroComParecerDeTeste.IncluirAsync(cenario);
        (await ContarAsync(cenario)).Should().Be(2);

        await cadastro.ConcluirEGravarAsync();
        (await ContarAsync(cenario)).Should().Be(1);

        await cadastro.DevolverEGravarAsync();
        (await ContarAsync(cenario)).Should().Be(2);
    }

    private static Task<int> ContarAsync(CenarioDeDesignacaoParaAutorizacao cenario) =>
        new AvaliacoesDaConvocacaoRepository(cenario.Contexto, AssuncaoNaTransacaoDeTeste.Espera)
            .ContarDaDesignacaoAsync(cenario.Presidencia.Id, CancellationToken.None);

    private static async Task<ParecerDaBanca> ConcluirSemGravarAsync(TransacaoQueRetemBloqueios transacao, CadastroComParecerDeTeste cadastro)
    {
        AvaliacaoDaConvocacao avaliacao = await transacao.Contexto.AvaliacoesDaConvocacao.SingleAsync(a => a.Id == cadastro.Avaliacao.Id);
        ParecerDaBanca parecer = cadastro.Concluir(avaliacao, ultimoParecer: null);
        transacao.Contexto.Add(parecer);
        return parecer;
    }

    private static async Task<Guid> ConcluirNaTransacaoAsync(TransacaoQueRetemBloqueios transacao, CadastroComParecerDeTeste cadastro)
    {
        ParecerDaBanca parecer = await ConcluirSemGravarAsync(transacao, cadastro);
        await transacao.Contexto.SaveChangesAsync();
        return parecer.Id;
    }

    private static async Task<PostgresException> RecusaDaConclusaoAsync(
        TransacaoQueRetemBloqueios transacao, CadastroComParecerDeTeste cadastro)
    {
        await ConcluirSemGravarAsync(transacao, cadastro);
        return await EncaminhamentosDeTeste.RecusaAoSalvarAsync(transacao.Contexto);
    }

    private async Task<ParecerDaBanca> LerParecerAsync(Guid id)
    {
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        return await leitura.PareceresDaBanca.AsNoTracking().Include(p => p.Itens).SingleAsync(p => p.Id == id);
    }

    private async Task<AvaliacaoDaConvocacao> LerAvaliacaoAsync(Guid id)
    {
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        return await leitura.AvaliacoesDaConvocacao.AsNoTracking().SingleAsync(a => a.Id == id);
    }

    private async Task ConferirDevolucaoAsync(DevolucaoDaAvaliacao gravada)
    {
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        DevolucaoDaAvaliacao lida = await leitura.DevolucoesDaAvaliacao.AsNoTracking().SingleAsync(d => d.Id == gravada.Id);
        Retrato(lida).Should().Be(Retrato(gravada));
    }

    private static string Retrato(DevolucaoDaAvaliacao devolucao) => JsonSerializer.Serialize(new
    {
        devolucao.AvaliacaoId,
        devolucao.ParecerId,
        devolucao.VotacaoId,
        devolucao.DevolvidaPorEmissor,
        devolucao.DevolvidaPorContaId,
        devolucao.DevolvidaEm,
        Justificativa = devolucao.Justificativa.ParaBytes(),
    });

    private static string Retrato(ParecerDaBanca parecer) => JsonSerializer.Serialize(new
    {
        Cabecalho = Cabecalho(parecer),
        Itens = parecer.Itens.OrderBy(i => i.Id).Select(i => new
        { i.Id, i.ParecerId, i.ComprovanteId, i.ExigenciaId, i.OcorrenciaId, Conteudo = i.Conteudo.ParaBytes() }),
    });

    private static object Cabecalho(ParecerDaBanca parecer) => new
    {
        parecer.Id,
        parecer.AvaliacaoId,
        parecer.AtribuicaoId,
        parecer.DesignacaoId,
        parecer.Numero,
        parecer.ParecerSubstituidoId,
        parecer.ComprovantesConferidos,
        Autoria = new { parecer.RegistradoPorEmissor, parecer.RegistradoPorContaId, parecer.RegistradoEm },
        Conteudo = parecer.Conteudo.ParaBytes(),
        Marcacoes = parecer.Marcacoes.ParaBytes(),
    };
}
