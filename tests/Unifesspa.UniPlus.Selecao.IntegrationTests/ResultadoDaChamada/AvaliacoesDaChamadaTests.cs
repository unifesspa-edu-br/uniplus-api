namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

/// <summary>As avaliações de uma chamada lidas do banco.</summary>
[Trait("Category", "Integration")]
public sealed class AvaliacoesDaChamadaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "A avaliação conta como concluída só enquanto tem parecer que vale: a devolvida volta a faltar")]
    public async Task ContarPorBanca_ConcluidaEDevolvida_VoltaAFaltar()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        await CadastroComParecerDeTeste.IncluirAsync(cenario);
        Guid banca = cenario.Banca.BancaId;

        (await ContarAsync(cenario, cadastro)).Should().Equal(new AvaliacoesDaBanca(banca, Total: 1, Concluidas: 0));
        await cadastro.ConcluirEGravarAsync();
        (await ContarAsync(cenario, cadastro)).Should().Equal(new AvaliacoesDaBanca(banca, Total: 1, Concluidas: 1));
        await cadastro.DevolverEGravarAsync();
        (await ContarAsync(cenario, cadastro)).Should().Equal(new AvaliacoesDaBanca(banca, Total: 1, Concluidas: 0));
    }

    [Fact(DisplayName = "As avaliações das inscrições pedidas trazem o parecer que vale; a inscrição de outra chamada e a não pedida ficam fora")]
    public async Task ListarDasInscricoes_ComParecer_TrazOVigente()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        CadastroComParecerDeTeste deOutraChamada = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        ParecerDaBanca parecer = await cadastro.ConcluirEGravarAsync();
        EncaminhamentoDaConvocacao encaminhamento = Encaminhamento(cenario, cadastro);
        Guid[] pedidas = [encaminhamento.InscricaoId, Encaminhamento(cenario, deOutraChamada).InscricaoId];

        (await Repositorio(cenario).ListarDasInscricoesAsync(Chamada(cenario, cadastro), pedidas, CancellationToken.None))
            .Should().Equal(new AvaliacaoNaAnalise(
                encaminhamento.ConvocacaoId, encaminhamento.PrimeiraBancaDaAnaliseId, parecer.AvaliacaoId, parecer.Id, encaminhamento.InscricaoId));
        (await Repositorio(cenario).ListarDasInscricoesAsync(Chamada(cenario, cadastro), [], CancellationToken.None)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem assinou parecer consta como quem avaliou, e a avaliação sem parecer nem votação não consta")]
    public async Task ListarQuemAvaliou_DoParecer()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste comParecer = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        CadastroComParecerDeTeste semParecer = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        await comParecer.ConcluirEGravarAsync();

        ILookup<Guid, PessoaDaBanca> quem = await Repositorio(cenario)
            .ListarQuemAvaliouAsync([comParecer.Avaliacao.Id, semParecer.Avaliacao.Id], CancellationToken.None);

        quem[comParecer.Avaliacao.Id].Select(static pessoa => (pessoa.Emissor, pessoa.ContaId))
            .Should().Equal((CenarioDeDesignacaoParaAutorizacao.Presidente.Emissor, CenarioDeDesignacaoParaAutorizacao.Presidente.ContaId));
        quem.Contains(semParecer.Avaliacao.Id).Should().BeFalse();
    }

    [Fact(DisplayName = "Os pareceres pedidos vêm com todos os documentos, sem ficar no contexto para alteração")]
    public async Task ListarPareceres_TrazOsDocumentos()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ParecerDaBanca parecer = await (await CadastroComParecerDeTeste.IncluirAsync(cenario)).ConcluirEGravarAsync();
        await (await CadastroComParecerDeTeste.IncluirAsync(cenario)).ConcluirEGravarAsync();
        cenario.Contexto.ChangeTracker.Clear();

        ParecerDaBanca lido = (await Repositorio(cenario).ListarPareceresAsync([parecer.Id], CancellationToken.None))
            .Should().ContainSingle().Subject;

        lido.Id.Should().Be(parecer.Id);
        lido.Itens.Select(static item => item.Id).Should().BeEquivalentTo(parecer.Itens.Select(static item => item.Id));
        cenario.Contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    // Cada cadastro do cenário é de uma chamada própria, então o segundo não pode entrar na conta do primeiro.
    private static Task<IReadOnlyList<AvaliacoesDaBanca>> ContarAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, CadastroComParecerDeTeste cadastro) =>
        Repositorio(cenario).ContarPorBancaAsync(Chamada(cenario, cadastro), CancellationToken.None);

    private static AvaliacoesDaConvocacaoRepository Repositorio(CenarioDeDesignacaoParaAutorizacao cenario) =>
        new(cenario.Contexto, AssuncaoNaTransacaoDeTeste.Espera);

    private static ChamadaAvaliada Chamada(CenarioDeDesignacaoParaAutorizacao cenario, CadastroComParecerDeTeste cadastro) =>
        new(cenario.ProcessoId, cenario.VersaoId, Encaminhamento(cenario, cadastro).ChamadaId);

    private static EncaminhamentoDaConvocacao Encaminhamento(CenarioDeDesignacaoParaAutorizacao cenario, CadastroComParecerDeTeste cadastro) =>
        cenario.Contexto.EncaminhamentosDaConvocacao.Local.Single(e => e.Id == cadastro.Avaliacao.EncaminhamentoId);
}
