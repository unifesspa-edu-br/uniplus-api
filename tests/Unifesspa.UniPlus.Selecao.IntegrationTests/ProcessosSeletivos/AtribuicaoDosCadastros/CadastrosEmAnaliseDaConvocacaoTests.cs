namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

/// <summary>Em que bancas o cadastro de uma convocação está em análise: com alguém e sem resultado.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CadastrosEmAnaliseDaConvocacaoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task ListarBancas_LivreAssumidoEConcluido_SoDevolveABancaDoAssumido()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, comPreAnalise: true);
        DesignacaoNaBanca designacao = await DesignarNaPreAnaliseAsync(pessoa);
        (_, Guid daPreAnalise) = await pessoa.Cenario.NovaConvocacaoNasDuasBancasAsync();
        EncaminhamentoDaConvocacao encaminhamento = await EncaminhamentoDeAsync(pessoa.Cenario, daPreAnalise);

        (await ListarAsync(pessoa.Cenario, encaminhamento)).Should().BeEmpty();
        AvaliacaoDaConvocacao avaliacao = await AssumirAsync(pessoa.Cenario, daPreAnalise, designacao);
        (await ListarAsync(pessoa.Cenario, encaminhamento)).Should().Equal(encaminhamento.BancaId);
        await ConcluirAsync(pessoa.Cenario, avaliacao, designacao);
        (await ListarAsync(pessoa.Cenario, encaminhamento)).Should().BeEmpty();
    }

    [Fact]
    public async Task ListarBancas_CadastroDaAnaliseSoReservado_NaoDevolveABanca()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, comPreAnalise: true);
        // Reservado: quem concluiu a pré-análise está designado na banca de análise, e ninguém assumiu o cadastro nela.
        await pessoa.DesignarAsync();
        DesignacaoNaBanca naPreAnalise = await DesignarNaPreAnaliseAsync(pessoa);
        (Guid daAnalise, Guid daPreAnalise) = await pessoa.Cenario.NovaConvocacaoNasDuasBancasAsync();
        EncaminhamentoDaConvocacao encaminhamento = await EncaminhamentoDeAsync(pessoa.Cenario, daAnalise);
        await ConcluirAsync(pessoa.Cenario, await AssumirAsync(pessoa.Cenario, daPreAnalise, naPreAnalise), naPreAnalise);

        (await pessoa.Cenario.CadastroAsync(daAnalise)).DesignacaoId.Should().BeNull();
        (await ListarAsync(pessoa.Cenario, encaminhamento)).Should().BeEmpty();
    }

    [Fact]
    public async Task ListarBancas_CadastroDevolvido_VoltaADevolverABanca()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, comPreAnalise: true);
        DesignacaoNaBanca designacao = await pessoa.DesignarAsync();
        (Guid daAnalise, _) = await pessoa.Cenario.NovaConvocacaoNasDuasBancasAsync();
        EncaminhamentoDaConvocacao encaminhamento = await EncaminhamentoDeAsync(pessoa.Cenario, daAnalise);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirNaAsync(pessoa.Cenario.Designacoes,
            await pessoa.Cenario.Designacoes.Contexto.AvaliacoesDaConvocacao.SingleAsync(a => a.Id == daAnalise), designacao);

        await cadastro.ConcluirEGravarAsync();
        (await ListarAsync(pessoa.Cenario, encaminhamento)).Should().BeEmpty();
        await cadastro.DevolverEGravarAsync();
        (await ListarAsync(pessoa.Cenario, encaminhamento)).Should().Equal(encaminhamento.BancaId);
    }

    [Fact(DisplayName = "O aviso lê a banca na chamada e o cadastro só enquanto alguém está com ele e não o concluiu")]
    public async Task ListarNaChamada_LivreAssumidoEConcluido_SoDevolveOAssumido()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, comPreAnalise: true);
        DesignacaoNaBanca designacao = await DesignarNaPreAnaliseAsync(pessoa);
        (_, Guid daPreAnalise) = await pessoa.Cenario.NovaConvocacaoNasDuasBancasAsync();
        EncaminhamentoDaConvocacao encaminhamento = await EncaminhamentoDeAsync(pessoa.Cenario, daPreAnalise);
        BancaNaChamada banca = new(encaminhamento.ProcessoSeletivoId, encaminhamento.BancaId, encaminhamento.ChamadaId);

        await ConferirLeituraDoAvisoAsync(pessoa.Cenario, banca);
        AvaliacaoDaConvocacao avaliacao = await AssumirAsync(pessoa.Cenario, daPreAnalise, designacao);
        await ConferirLeituraDoAvisoAsync(pessoa.Cenario, banca, (daPreAnalise, encaminhamento.ConvocacaoId, designacao.Id));
        await ConcluirAsync(pessoa.Cenario, avaliacao, designacao);
        await ConferirLeituraDoAvisoAsync(pessoa.Cenario, banca);
    }

    // A banca aparece na lista se, e só se, há cadastro para ler nela.
    private static async Task ConferirLeituraDoAvisoAsync(
        CenarioDeCadastrosDaBanca cenario, BancaNaChamada banca, params (Guid Cadastro, Guid Convocacao, Guid Designacao)[] esperados)
    {
        AvaliacoesDaConvocacaoRepository repositorio = Repositorio(cenario);
        (await repositorio.ListarBancasEChamadasComCadastroEmAnaliseAsync(CancellationToken.None))
            .Count(lida => lida == banca).Should().Be(esperados.Length == 0 ? 0 : 1);
        (await repositorio.ListarEmAnaliseNaChamadaAsync(banca, CancellationToken.None))
            .Select(static cadastro => (cadastro.Avaliacao.Id, cadastro.ConvocacaoId, cadastro.Avaliacao.DesignacaoId!.Value))
            .Should().Equal(esperados);
    }

    private static AvaliacoesDaConvocacaoRepository Repositorio(CenarioDeCadastrosDaBanca cenario) =>
        new(cenario.Designacoes.Contexto, Options.Create(new TravaDoProcessoOptions()));

    private static async Task<DesignacaoNaBanca> DesignarNaPreAnaliseAsync(AssuncaoPelaRotaDeTeste pessoa)
    {
        VinculosDaBanca preAnalise = await pessoa.Cenario.Designacoes.BancaDaEtapaAsync(TipoDeBanca.PreAnaliseDocumental);
        return await pessoa.Cenario.Designacoes.DesignarAsync(
            preAnalise, new(TestAuthHandler.DefaultIssuer, pessoa.Conta), FuncaoNaBanca.Integrante);
    }

    private static Task<EncaminhamentoDaConvocacao> EncaminhamentoDeAsync(CenarioDeCadastrosDaBanca cenario, Guid cadastro) =>
        (from avaliacao in cenario.Designacoes.Contexto.AvaliacoesDaConvocacao
         join encaminhamento in cenario.Designacoes.Contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
         where avaliacao.Id == cadastro
         select encaminhamento).AsNoTracking().SingleAsync();

    private static async Task<AvaliacaoDaConvocacao> AssumirAsync(
        CenarioDeCadastrosDaBanca cenario, Guid cadastro, DesignacaoNaBanca designacao)
    {
        AvaliacaoDaConvocacao avaliacao = await cenario.Designacoes.Contexto.AvaliacoesDaConvocacao.SingleAsync(a => a.Id == cadastro);
        cenario.Designacoes.Contexto.Add(avaliacao.Assumir(designacao, DateTimeOffset.UtcNow).Value!);
        await cenario.Designacoes.Contexto.SaveChangesAsync();
        return avaliacao;
    }

    private static async Task ConcluirAsync(
        CenarioDeCadastrosDaBanca cenario, AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca designacao)
    {
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([1]), null, [], []);
        cenario.Designacoes.Contexto.Add(
            avaliacao.ConcluirPreAnalise(designacao, cifrada, [Guid.CreateVersion7()], null, DateTimeOffset.UtcNow).Value!);
        await cenario.Designacoes.Contexto.SaveChangesAsync();
    }

    private static Task<IReadOnlyList<Guid>> ListarAsync(CenarioDeCadastrosDaBanca cenario, EncaminhamentoDaConvocacao encaminhamento) =>
        Repositorio(cenario)
            .ListarBancasComCadastroEmAnaliseAsync(encaminhamento.InscricaoId, encaminhamento.ConvocacaoId, CancellationToken.None);
}
