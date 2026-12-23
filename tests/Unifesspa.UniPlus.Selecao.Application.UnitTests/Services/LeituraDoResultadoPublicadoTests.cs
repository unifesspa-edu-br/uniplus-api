namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDoResultadoPublicadoTests
{
    private static readonly DateTimeOffset Agora = new(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly IdentidadeDoItemDoEdital Item = DaFase("DEFINITIVO");

    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IAtoDoProcessoRepository _atos = Substitute.For<IAtoDoProcessoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IPublicacoesDoCalculoRepository _publicacoes = Substitute.For<IPublicacoesDoCalculoRepository>();
    private readonly List<AtoDoProcesso> _doProcesso = [];
    private readonly VersaoConfiguracao _primeira;
    private readonly VersaoConfiguracao _segunda;

    public LeituraDoResultadoPublicadoTests()
    {
        _primeira = VersaoConfiguracao.Abrir(_processoId, Documento(), Guid.CreateVersion7(), "conta-1", Agora);
        _segunda = VersaoConfiguracao.Suceder(_primeira, Documento(), Guid.CreateVersion7(), "conta-1", Agora.AddDays(1));
        _processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns([_primeira, _segunda]);
        _atos.ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_ => _doProcesso.ToList());
        Declara(_primeira);
        Declara(_segunda);
    }

    [Fact(DisplayName = "O item que nunca saiu responde não publicado")]
    public async Task Ler_ItemQueNuncaSaiu_NaoPublicado()
    {
        PublicarComCalculo(Original(1, DaFase("PRELIMINAR")));

        (await LerAsync()).Value.Should().Be(new ResultadoPublicadoDoItem.NaoPublicado());
    }

    [Fact(DisplayName = "O item publicado sem cálculo ligado informa o ato")]
    public async Task Ler_AtoSemLigacao_SemCalculo()
    {
        AtoDoProcesso ato = Original(1);

        (await LerAsync()).Value.Should().Be(new ResultadoPublicadoDoItem.SemCalculo(ato.Id));
    }

    [Fact(DisplayName = "O item publicado com cálculo informa o ato e o cálculo")]
    public async Task Ler_AtoComLigacao_ComCalculo()
    {
        AtoDoProcesso ato = Original(1);
        PublicacaoDoCalculo publicacao = PublicarComCalculo(ato);

        (await LerAsync()).Value.Should().Be(new ResultadoPublicadoDoItem.ComCalculo(ato.Id, publicacao.CalculoId));
    }

    [Fact(DisplayName = "Depois de duas correções, o ato informado é o da última")]
    public async Task Ler_Corrigido_InformaAUltimaCorrecao()
    {
        AtoDoProcesso original = Original(1);
        PublicacaoDoCalculo daOriginal = PublicarComCalculo(original);
        AtoDoProcesso primeira = Correcao(original);
        PublicacaoDoCalculo daPrimeira = Repetir(primeira, daOriginal);
        AtoDoProcesso segunda = Correcao(primeira);
        Repetir(segunda, daPrimeira);

        (await LerAsync()).Value.Should().Be(new ResultadoPublicadoDoItem.ComCalculo(segunda.Id, daOriginal.CalculoId));
    }

    [Fact(DisplayName = "O ciclo reaberto por retificação responde não publicado, ainda que o anterior tenha cálculo")]
    public async Task Ler_CicloReaberto_NaoPublicado()
    {
        PublicarComCalculo(Original(1));
        RetificarComResultadoNovo();

        (await LerAsync()).Value.Should().Be(new ResultadoPublicadoDoItem.NaoPublicado());
    }

    [Fact(DisplayName = "A retificação posterior à versão vigente informada não reabre o ciclo")]
    public async Task Ler_VersaoAnteriorARetificacao_ContinuaPublicado()
    {
        AtoDoProcesso ato = Original(1);
        PublicacaoDoCalculo publicacao = PublicarComCalculo(ato);
        RetificarComResultadoNovo();

        (await LerAsync(numeroDaVersaoVigente: 1)).Value.Should().Be(new ResultadoPublicadoDoItem.ComCalculo(ato.Id, publicacao.CalculoId));
    }

    [Fact(DisplayName = "No segundo ciclo publicado valem o ato e o cálculo dele, e não os do primeiro")]
    public async Task Ler_SegundoCiclo_InformaOCalculoDele()
    {
        AtoDoProcesso primeiro = Original(1);
        PublicarComCalculo(primeiro);
        RetificarComResultadoNovo();
        AtoDoProcesso segundo = Original(2, substitui: primeiro);
        PublicacaoDoCalculo doSegundo = PublicarComCalculo(segundo);

        (await LerAsync()).Value.Should().Be(new ResultadoPublicadoDoItem.ComCalculo(segundo.Id, doSegundo.CalculoId));
    }

    [Fact(DisplayName = "No segundo ciclo publicado sem cálculo, o do primeiro não é informado")]
    public async Task Ler_SegundoCicloSemLigacao_SemCalculo()
    {
        AtoDoProcesso primeiro = Original(1);
        PublicarComCalculo(primeiro);
        RetificarComResultadoNovo();
        AtoDoProcesso segundo = Original(2, substitui: primeiro);

        (await LerAsync()).Value.Should().Be(new ResultadoPublicadoDoItem.SemCalculo(segundo.Id));
    }

    [Fact(DisplayName = "Quando uma versão não se lê, a leitura falha em vez de responder não publicado")]
    public async Task Ler_VersaoIlegivel_Falha()
    {
        _codecs.Reidratar(_segunda).Returns(Result<EnvelopeReidratado>.Failure(new DomainError(ErrosCodecEnvelope.IntegridadeViolada, "Hash diferente.")));

        Result<ResultadoPublicadoDoItem> leitura = await LerAsync();

        leitura.IsFailure.Should().BeTrue();
        leitura.Error!.Code.Should().Be(ErrosCodecEnvelope.IntegridadeViolada);
    }

    [Fact(DisplayName = "Quando o banco falha ao ler o cálculo do ato, a falha sobe em vez de virar publicação sem cálculo")]
    public async Task Ler_FalhaAoLerOCalculo_Propaga()
    {
        Original(1);
        _publicacoes.ObterDoAtoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).ThrowsAsync(new TimeoutException());

        await FluentActions.Awaiting(() => LerAsync()).Should().ThrowAsync<TimeoutException>();
    }

    private Task<Result<ResultadoPublicadoDoItem>> LerAsync(int numeroDaVersaoVigente = 2) =>
        new LeituraDoResultadoPublicado(new LeituraDosCiclosDosItens(_atos, new DeclaracoesDeCicloNovoDasVersoes(_processos, _codecs)), _publicacoes)
            .LerAsync(_processoId, Item, numeroDaVersaoVigente, CancellationToken.None);

    private PublicacaoDoCalculo PublicarComCalculo(AtoDoProcesso original) => Conhecida(PublicacaoDoCalculo.Registrar(
        original, Guid.CreateVersion7(), OcorrenciaDoItemDoEdital.Criar(_processoId, original.ItemDoEdital!, original.CicloDoItem!.Value)));

    private PublicacaoDoCalculo Repetir(AtoDoProcesso correcao, PublicacaoDoCalculo doAtoCorrigido) =>
        Conhecida(PublicacaoDoCalculo.Repetir(correcao, doAtoCorrigido));

    private PublicacaoDoCalculo Conhecida(PublicacaoDoCalculo publicacao)
    {
        _publicacoes.ObterDoAtoAsync(publicacao.AtoDoProcessoId, Arg.Any<CancellationToken>()).Returns(publicacao);
        return publicacao;
    }

    private void RetificarComResultadoNovo()
    {
        Ato(_segunda.AtoCriadorId, publicacao: null);
        Declara(_segunda, Item);
    }

    private void Declara(VersaoConfiguracao versao, params IdentidadeDoItemDoEdital[] resultadosNovos)
    {
        EnvelopeReidratado basico = ApoioDaListaDeInscricoes.EnvelopeComOfertas();
        RetificacaoDoEdital? retificacao = versao.NumeroVersao == 1 ? null : new(Guid.CreateVersion7(), "Correção do prazo", resultadosNovos);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new EnvelopeReidratado(
            basico.Configuracao, basico.Dados, basico.HashDocumento, basico.FusoHorario, retificacao, conformidade: null, basico.DadosDeCatalogo)));
    }

    private AtoDoProcesso Original(int ciclo, IdentidadeDoItemDoEdital? item = null, AtoDoProcesso? substitui = null) =>
        Ato(Guid.CreateVersion7(), PublicacaoDoItemDoEdital.Original(item ?? Item, ciclo, substitui?.Id));

    private AtoDoProcesso Correcao(AtoDoProcesso corrigido) => Ato(Guid.CreateVersion7(), PublicacaoDoItemDoEdital.Correcao(Item), corrigido.Id);

    // A ordem de registro vem do banco; aqui ela é a ordem em que o teste cria os atos.
    private AtoDoProcesso Ato(Guid atoId, PublicacaoDoItemDoEdital? publicacao, Guid? corrige = null)
    {
        AtoDoProcesso ato = AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                atoId, _processoId, "RESULTADO_FINAL", "Resultado final", "1/2027", new DateOnly(2027, 1, 20), "Diretor do CEPS", "ceps", "psm-medicina-2027",
                Guid.CreateVersion7(), [], PublicacaoDoItem: publicacao, AtoCorrigidoId: corrige, MotivoDaCorrecao: corrige is null ? null : "Erro de digitação"),
            Agora).Value!;
        using ContextoDosAtos contexto = new();
        contexto.Entry(ato).Property(a => a.OrdemDeRegistro).CurrentValue = _doProcesso.Count + 1;
        _doProcesso.Add(ato);
        return ato;
    }

    private static IdentidadeDoItemDoEdital DaFase(string papel) =>
        IdentidadeDoItemDoEdital.DaChaveGravada($"fase:0193d7c0-0000-7000-8000-000000000001|RESULTADO_FINAL|{papel}");

    private static Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao.DocumentoCongelado Documento() => new([1], "0.0.22", "canonical-json/sha256@v1", new string('a', 64));

    private sealed class ContextoDosAtos : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseNpgsql("Host=localhost;Database=teste");

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<AtoDoProcesso>().Ignore(a => a.Anexos).Ignore(a => a.PublicacaoComContexto).Ignore(a => a.PreliminaresDoDefinitivo);
    }
}
