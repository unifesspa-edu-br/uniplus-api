namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoCadastroDasBancas;

/// <summary>O que a mudança do cadastro e a lista das análises leem do PostgreSQL: a revisão, a banca, os últimos parâmetros da entrevista e quem espera resultado.</summary>
public sealed class CadastroDasBancasLeituraTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "A revisão da lista é a do cadastro lido para mudar, avança com a mudança e fica igual sem mudança")]
    public async Task Revisao_AvancaSoComAMudanca()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo, Periodo(1, 0, 4));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CadastroDaBancaRepository cadastros = new(contexto);
        CadastroDaBanca cadastro = await ObterAsync(contexto, processo, banca);
        RevisaoDoRegistro antes = cadastros.ObterRevisao(cadastro);
        antes.Should().NotBe(RevisaoDoRegistro.SemRegistro).And.Be((await ListarAsync(processo, banca))[banca].Revisao);

        await contexto.SaveChangesAsync();
        cadastros.ObterRevisao(cadastro).Should().Be(antes);
        cadastro.Alterar(new("Banca A", "Bloco 1", [Periodo(1, 1, 5)]), Autora, Instante).IsSuccess.Should().BeTrue();
        await contexto.SaveChangesAsync();

        cadastros.ObterRevisao(cadastro).Should().NotBe(antes).And.Be((await ListarAsync(processo, banca))[banca].Revisao);
    }

    [Fact(DisplayName = "A lista traz os cadastros com os períodos, sem a banca que não tem cadastro nem as de outro processo")]
    public async Task Listar_SoAsQueTemCadastro()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        ProcessoSeletivo outro = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo, Periodo(1, 0, 4));

        IReadOnlyDictionary<Guid, CadastroNaRevisao> lidos = await ListarAsync(
            processo, banca, CenarioDeDesignacaoEmBanca.Banca(processo), await CadastrarAsync(fixture, outro));

        lidos.Should().ContainSingle().Which.Value.Cadastro.PeriodosDeTrabalho.Should().ContainSingle();
    }

    [Fact(DisplayName = "A banca se acha no processo dela enquanto o edital não a retira")]
    public async Task ObterBanca_NaoRetirada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CadastroDaBancaRepository cadastros = new(contexto);

        (await cadastros.ObterBancaAsync(processo.Id, banca, default))!.Id.Should().Be(banca);
        (await cadastros.ObterBancaAsync(Guid.CreateVersion7(), banca, default)).Should().BeNull();
        await using (IDbContextTransaction retirada = await contexto.Database.BeginTransactionAsync())
        {
            await CenarioDeDesignacaoEmBanca.RetirarBancaAsync(contexto, banca);
            await retirada.CommitAsync();
        }

        (await cadastros.ObterBancaAsync(processo.Id, banca, default)).Should().BeNull();
    }

    [Fact(DisplayName = "De cada análise vem só a última definição de parâmetros, e a sem definição fica de fora")]
    public async Task ListarUltimas_SoAUltima()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await DefinirParametrosAsync(fixture, processo, 20, 30);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ParametrosDaEntrevistaRepository parametros = new(contexto);

        (await parametros.ListarUltimasAsync(processo.Id, [banca, Guid.CreateVersion7()], default)).Values
            .Select(static definicao => (definicao.BancaId, definicao.Numero, definicao.DuracaoEmMinutos)).Should().Equal((banca, 2, 30));
        (await parametros.ListarUltimasAsync(Guid.CreateVersion7(), [banca], default)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Conta quem a banca recebeu e ainda não tem o resultado, sem as pessoas de outra banca")]
    public async Task ContarSemResultado_SoDaBanca()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca outra = await cenario.BancaDaEtapaAsync();
        await EncaminhamentosDeTeste.GravarUmAsync(cenario);
        await EncaminhamentosDeTeste.GravarUmAsync(cenario);
        await EncaminhamentosDeTeste.GravarUmAsync(cenario, outra.BancaId);
        AvaliacoesDaConvocacaoRepository avaliacoes = new(cenario.Contexto, Options.Create(new TravaDoProcessoOptions()));

        (await avaliacoes.ContarSemResultadoNaBancaAsync(cenario.Banca.BancaId, default)).Should().Be(2);
        (await avaliacoes.ContarSemResultadoNaBancaAsync(outra.BancaId, default)).Should().Be(1);
        (await avaliacoes.ContarSemResultadoNaBancaAsync(Guid.CreateVersion7(), default)).Should().Be(0);
    }

    private async Task<IReadOnlyDictionary<Guid, CadastroNaRevisao>> ListarAsync(ProcessoSeletivo processo, params Guid[] bancas)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await new CadastroDaBancaRepository(contexto).ListarParaLeituraAsync(processo.Id, bancas, default);
    }
}
