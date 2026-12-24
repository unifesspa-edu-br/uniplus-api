namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class BancasDaUnidadeTests
{
    private readonly BancaRequerida _daFase = BancasDeTeste.DaFase(TipoDeBanca.Entrevista, BancasDaChamadaDeTeste.Chave("da_fase"));
    private readonly BancaDaEtapa _a = BancasDaChamadaDeTeste.Banca("a", TipoDeBanca.AnaliseDocumental);
    private readonly BancaDaEtapa _b = BancasDaChamadaDeTeste.Banca("b", TipoDeBanca.AnaliseDocumental);
    private readonly ConfiguracaoPublicada _configuracao;

    public BancasDaUnidadeTests() => _configuracao = BancasDaChamadaDeTeste.Configuracao(
        BancasDaChamadaDeTeste.Fase(_daFase), [BancasDaChamadaDeTeste.Etapa(1, null, _a, _b)], new Dictionary<string, string[]?>());

    private IEnumerable<Guid> DaEtapa => _configuracao.Avaliacao.Etapas.Single().Bancas.Select(static banca => banca.Id);

    private IEnumerable<Guid> DaFase => _configuracao.Cronograma.CronogramaFases
        .Single(static fase => fase.Chave == BancasDaChamadaDeTeste.ChaveDaFase).BancasRequeridas.Select(static banca => banca.Id);

    [Fact(DisplayName = "Sem banca cadastrada, a configuração fica com as bancas do edital")]
    public async Task Acrescentar_SemCadastrada_NaoMuda()
    {
        (await LerAsync(new BancaNoCadastroDaUnidade(_a.Id, null, "Banca da manhã"))).AcrescentarA(_configuracao);

        DaEtapa.Should().Equal(_a.Id, _b.Id);
        DaFase.Should().Equal(_daFase.Id);
    }

    [Fact(DisplayName = "As cadastradas vêm depois de todas as do edital, na ordem do cadastro")]
    public async Task Acrescentar_NaEtapa_DepoisDasDoEdital()
    {
        (Guid primeira, Guid segunda, Guid terceira) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

        (await LerAsync(new(segunda, _b.Id, null), new(primeira, _a.Id, null), new(terceira, _b.Id, null))).AcrescentarA(_configuracao);

        DaEtapa.Should().Equal(_a.Id, _b.Id, segunda, primeira, terceira);
    }

    [Fact(DisplayName = "A cadastrada na fase tem a chave e as regras da origem e só o identificador próprio")]
    public async Task Acrescentar_NaFase_RepeteAsRegrasDaOrigem()
    {
        Guid cadastrada = Guid.CreateVersion7();

        (await LerAsync(new BancaNoCadastroDaUnidade(cadastrada, _daFase.Id, null))).AcrescentarA(_configuracao);

        BancaRequerida lida = _configuracao.Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas).Single(banca => banca.Id == cadastrada);
        (lida.Chave, lida.Tipo, lida.RegraDeDeliberacao).Should().Be((_daFase.Chave, _daFase.Tipo, _daFase.RegraDeDeliberacao));
        DaFase.Should().Equal(_daFase.Id, cadastrada);
    }

    [Fact(DisplayName = "A cadastrada cuja origem não está na configuração fica de fora")]
    public async Task Acrescentar_SemAOrigem_FicaDeFora()
    {
        (await LerAsync(new BancaNoCadastroDaUnidade(Guid.CreateVersion7(), Guid.CreateVersion7(), null))).AcrescentarA(_configuracao);

        DaEtapa.Should().Equal(_a.Id, _b.Id);
        DaFase.Should().Equal(_daFase.Id);
    }

    [Fact(DisplayName = "Acrescentar de novo não repete a banca")]
    public async Task Acrescentar_DuasVezes_NaoRepete()
    {
        Guid cadastrada = Guid.CreateVersion7();
        BancasDaUnidade bancas = await LerAsync(new BancaNoCadastroDaUnidade(cadastrada, _a.Id, null));

        bancas.AcrescentarA(_configuracao);
        bancas.AcrescentarA(_configuracao);

        DaEtapa.Should().Equal(_a.Id, _b.Id, cadastrada);
    }

    [Fact(DisplayName = "O nome é o do cadastro, e a banca do edital é a origem ou a própria")]
    public async Task NomeEOrigem_PorBanca()
    {
        (Guid cadastrada, Guid desconhecida) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        BancasDaUnidade bancas = await LerAsync(new(cadastrada, _a.Id, "Banca da tarde"), new(_a.Id, null, "Banca da manhã"));

        new[] { cadastrada, _a.Id, desconhecida }.Select(bancas.NomeDa).Should().Equal("Banca da tarde", "Banca da manhã", null);
        new[] { cadastrada, _a.Id, desconhecida }.Select(bancas.DeclaradaNoEdital).Should().Equal(_a.Id, _a.Id, desconhecida);
    }

    private static Task<BancasDaUnidade> LerAsync(params BancaNoCadastroDaUnidade[] bancas)
    {
        Guid processo = Guid.CreateVersion7();
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        processos.ListarBancasNoCadastroDaUnidadeAsync(processo, Arg.Any<CancellationToken>()).Returns(bancas);
        return BancasDaUnidade.LerAsync(processos, processo, CancellationToken.None);
    }
}
