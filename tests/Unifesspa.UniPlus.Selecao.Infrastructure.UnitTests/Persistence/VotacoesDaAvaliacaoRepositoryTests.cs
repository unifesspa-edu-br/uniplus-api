namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class VotacoesDaAvaliacaoRepositoryTests : IDisposable
{
    private readonly ServiceProvider _provedor = new ServiceCollection().AddLogging()
        .AddUniPlusEncryption(configure: static opcoes => opcoes.LocalKey = Convert.ToBase64String(new byte[32])).BuildServiceProvider();

    private static readonly DateTimeOffset Instante = new(2026, 1, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly UniPlusDbContext _contexto = ModeloDaSelecao.ContextoSemBanco();

    private CifradorDoParecer Cifrador => new(
        _provedor.GetRequiredService<IUniPlusEncryptionService>(), _provedor.GetRequiredService<IUniPlusBlindIndexService>());

    public void Dispose()
    {
        _contexto.Dispose();
        _provedor.Dispose();
    }

    private async Task<VotoDaAvaliacao> VotoAsync(SentidoDoMotivo? sentido)
    {
        Guid votoId = Guid.CreateVersion7();
        VotoPreparado? preparado = sentido is { } informado
            ? await Cifrador.CifrarAsync(new VotoEmClaro(
                new(votoId, informado, "observação"),
                new(votoId, EscolhaDaListaId: null, [new("assinatura", RespostaDaConferencia.Atendido)]),
                [Guid.CreateVersion7()]), CancellationToken.None)
            : null;
        return VotoDaAvaliacao.Criar(Guid.CreateVersion7(), 1, 1,
            new(new(Guid.CreateVersion7(), Guid.CreateVersion7(), FuncaoNaBanca.Integrante), 1, sentido,
                new("emissor", "conta-de-teste"), new(2026, 1, 2, 12, 0, 0, TimeSpan.Zero)),
            preparado);
    }

    /// <summary>Uma cópia só com as propriedades mapeadas, sem o que o registro guarda apenas na memória.</summary>
    private VotoDaAvaliacao CopiarSoOMapeado(VotoDaAvaliacao voto)
    {
        _contexto.Add(voto);
        PropertyValues colunas = _contexto.Entry(voto).CurrentValues.Clone();
        return (VotoDaAvaliacao)colunas.ToObject();
    }

    [Fact]
    public async Task Decifrar_CopiaSoComOMapeado_DevolveOQueOVotoDizia()
    {
        VotoDaAvaliacao gravado = await VotoAsync(SentidoDoMotivo.Desfavoravel);
        VotoDaAvaliacao lido = CopiarSoOMapeado(gravado);
        FluentActions.Invoking(() => lido.Sentido).Should().Throw<InvalidOperationException>();

        await new VotacoesDaAvaliacaoRepository(_contexto, Cifrador).DecifrarAsync([lido], CancellationToken.None);

        lido.LerEmClaro().TemOMesmoConteudoQue(gravado.LerEmClaro()).Should().BeTrue();
        lido.ComprovantesLidos.Should().Equal(gravado.ComprovantesLidos);
    }

    [Fact]
    public async Task Decifrar_RegistroDeQuemDeixouOLugar_NaoTemOQueDecifrar()
    {
        VotoDaAvaliacao lido = CopiarSoOMapeado(await VotoAsync(null));

        await new VotacoesDaAvaliacaoRepository(_contexto, Cifrador).DecifrarAsync([lido], CancellationToken.None);

        (lido.DeixouOLugar, lido.Sentido).Should().Be((true, null));
    }

    [Fact]
    public async Task Decifrar_ComConteudoDeOutroRegistro_Falha()
    {
        VotoDaAvaliacao um = await VotoAsync(SentidoDoMotivo.Favoravel);
        VotoDaAvaliacao outro = await VotoAsync(SentidoDoMotivo.Favoravel);
        _contexto.Add(um);
        PropertyValues colunas = _contexto.Entry(um).CurrentValues.Clone();
        colunas[nameof(VotoDaAvaliacao.Conteudo)] = outro.Conteudo;
        VotoDaAvaliacao trocado = (VotoDaAvaliacao)colunas.ToObject();

        Func<Task> decifrar = () =>
            new VotacoesDaAvaliacaoRepository(_contexto, Cifrador).DecifrarAsync([trocado], CancellationToken.None);

        await decifrar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Adicionar_VotoRegistrado_MarcaCadaRegistroParaInclusao()
    {
        VotoRegistrado registrado = new([await VotoAsync(null), await VotoAsync(SentidoDoMotivo.Favoravel)], Encerrada: null);

        await new VotacoesDaAvaliacaoRepository(_contexto, Cifrador).AdicionarAsync(registrado, CancellationToken.None);

        _contexto.ChangeTracker.Entries<VotoDaAvaliacao>().Should().HaveCount(2)
            .And.OnlyContain(static linha => linha.State == EntityState.Added);
    }

    private static VotacaoDaAvaliacao Votacao() => VotacaoDaAvaliacao.Criar(
        Guid.CreateVersion7(), 1,
        new(new(SentidoDoMotivo.Favoravel, 2, 1), FormaDoResultado.Maioria),
        [(new(Guid.CreateVersion7(), Guid.CreateVersion7(), Instante, Instante.AddHours(1)), true)],
        encerradaPor: null, Instante.AddHours(1));

    [Fact]
    public async Task Adicionar_VotoQueEncerrou_IncluiAVotacaoCifradaEOsIntegrantes()
    {
        VotacaoDaAvaliacao votacao = Votacao();
        VotoRegistrado registrado = new([await VotoAsync(SentidoDoMotivo.Favoravel)], votacao);

        await new VotacoesDaAvaliacaoRepository(_contexto, Cifrador).AdicionarAsync(registrado, CancellationToken.None);

        votacao.ResultadoCifrado.Should().NotBeNull();
        _contexto.ChangeTracker.Entries().Select(static linha => (linha.Entity.GetType(), linha.State)).Should().BeEquivalentTo(
        [
            (typeof(VotoDaAvaliacao), EntityState.Added), (typeof(VotacaoDaAvaliacao), EntityState.Added),
            (typeof(IntegranteDaVotacao), EntityState.Added),
        ]);
    }

    [Fact]
    public async Task Decifrar_VotacaoSoComOMapeado_DevolveOResultado()
    {
        VotacaoDaAvaliacao gravada = Votacao();
        VotacoesDaAvaliacaoRepository repositorio = new(_contexto, Cifrador);
        await repositorio.AdicionarAsync(gravada, CancellationToken.None);
        VotacaoDaAvaliacao lida = (VotacaoDaAvaliacao)_contexto.Entry(gravada).CurrentValues.Clone().ToObject();
        FluentActions.Invoking(() => lida.Resultado).Should().Throw<InvalidOperationException>();

        await repositorio.DecifrarAsync([lida], CancellationToken.None);

        lida.Resultado.Should().Be(gravada.Resultado);
    }
}
