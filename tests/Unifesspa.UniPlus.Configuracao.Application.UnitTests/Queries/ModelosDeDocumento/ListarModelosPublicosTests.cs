namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries.ModelosDeDocumento;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class ListarModelosPublicosTests
{
    [Fact]
    public async Task Handle_ModelosEFormatosForaDeOrdem_OrdenaEProjetaConteudo()
    {
        TipoDocumento primeiro = Tipo("RG", "Alfa");
        TipoDocumento segundo = Tipo("DOCUMENTO", "Zulu");
        ModeloDeDocumento modelo = Modelo(primeiro.Id);
        ModeloDeDocumento outro = Modelo(segundo.Id);
        IModeloDeDocumentoRepository repositorio = Substitute.For<IModeloDeDocumentoRepository>();
        IAcervoDosModelos acervo = Substitute.For<IAcervoDosModelos>();
        repositorio.ListarAtivosComArquivoCopiadoAsync(default).Returns([outro, modelo]);
        repositorio.ObterTiposAsync(Arg.Any<IReadOnlyCollection<Guid>>(), default)
            .Returns(new Dictionary<Guid, TipoDocumento> { [primeiro.Id] = primeiro, [segundo.Id] = segundo });
        acervo.EnderecoDe(Arg.Any<string>()).Returns(c => new Uri("https://acervo.example/" + c.Arg<string>()));
        ListaPublicaDeModelos resultado = await ListarModelosPublicosHandler.Handle(new(), repositorio, acervo, default);
        ConferirResultado(resultado.Modelos);
        await repositorio.Received(1).ObterTiposAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids =>
            ids.Count == 2 && ids.Contains(primeiro.Id) && ids.Contains(segundo.Id)), default);
    }

    [Fact]
    public async Task Handle_NomesComAcentosCaixaEEmpates_OrdenaPorTipoModeloECodigo()
    {
        TipoDocumento[] tipos = [Tipo("ZEBRA", "Zebra"), Tipo("BULA", "Bula"), Tipo("ACIDO", "Ácido"),
            Tipo("ABACO", "Ábaco"), Tipo("ANA_B", "ana"), Tipo("ANA_A", "Ana"), Tipo("ANA_C", "Ana"), Tipo("ANA_D", "Ana")];
        ModeloDeDocumento[] modelos = [Modelo(tipos[0].Id), Modelo(tipos[1].Id), Modelo(tipos[2].Id),
            Modelo(tipos[3].Id), Modelo(tipos[4].Id, "Árvore"), Modelo(tipos[5].Id, "banco"),
            Modelo(tipos[6].Id, "arvore"), Modelo(tipos[7].Id, "arvore")];
        IModeloDeDocumentoRepository repositorio = Substitute.For<IModeloDeDocumentoRepository>();
        repositorio.ListarAtivosComArquivoCopiadoAsync(default).Returns(modelos);
        repositorio.ObterTiposAsync(Arg.Any<IReadOnlyCollection<Guid>>(), default)
            .Returns(tipos.ToDictionary(t => t.Id));
        ListaPublicaDeModelos resultado = await ListarModelosPublicosHandler.Handle(new(), repositorio, CriarAcervo(), default);

        resultado.Modelos.Select(m => m.CodigoDoTipoDeDocumento).Should().Equal("ABACO", "ACIDO", "ANA_C", "ANA_D", "ANA_B", "ANA_A", "BULA", "ZEBRA");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_RepositorioInformaPendencia_DevolveIndicadorEConsultaAntesDaLista(bool pendente)
    {
        IModeloDeDocumentoRepository repositorio = Substitute.For<IModeloDeDocumentoRepository>();
        repositorio.ExisteCopiaPendenteAsync(default).Returns(pendente);
        repositorio.ListarAtivosComArquivoCopiadoAsync(default).Returns([]);
        repositorio.ObterTiposAsync(Arg.Any<IReadOnlyCollection<Guid>>(), default).Returns(new Dictionary<Guid, TipoDocumento>());

        ListaPublicaDeModelos resultado = await ListarModelosPublicosHandler.Handle(new(), repositorio, CriarAcervo(), default);

        resultado.CopiaPendente.Should().Be(pendente);
        repositorio.ReceivedCalls().Select(chamada => chamada.GetMethodInfo().Name).Should().ContainInOrder(
            nameof(IModeloDeDocumentoRepository.ExisteCopiaPendenteAsync),
            nameof(IModeloDeDocumentoRepository.ListarAtivosComArquivoCopiadoAsync));
    }

    private static IAcervoDosModelos CriarAcervo()
    {
        IAcervoDosModelos acervo = Substitute.For<IAcervoDosModelos>();
        acervo.EnderecoDe(Arg.Any<string>()).Returns(c => new Uri("https://acervo.example/" + c.Arg<string>()));
        return acervo;
    }

    private static void ConferirResultado(IReadOnlyList<ModeloPublicoDto> resultado)
    {
        resultado.Select(m => m.TipoDeDocumento).Should().Equal("Alfa", "Zulu");
        resultado.Select(m => m.CodigoDoTipoDeDocumento).Should().Equal("RG", "DOCUMENTO");
        resultado[0].Nome.Should().Be("Modelo");
        resultado[0].Descricao.Should().Be("Descrição");
        resultado[0].Arquivos.Select(a => a.Formato).Should().Equal("PDF", "DOCX");
        resultado[0].Arquivos[0].TamanhoEmBytes.Should().Be(42);
        resultado[0].Arquivos[0].Endereco.AbsoluteUri.Should().EndWith($"/{new string('a', 64)}.pdf");
    }

    private static TipoDocumento Tipo(string codigo, string nome) => TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(
        codigo, nome, null, "IDENTIFICACAO", ["PDF"], 10 * 1024 * 1024, ClassificacaoDeProtecao.Pessoal,
        "Comprovação documental.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    private static ModeloDeDocumento Modelo(Guid tipoId, string nome = "Modelo")
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new(nome, "Descrição", tipoId)).Value!;
        TimeProvider clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        foreach (string formato in new[] { "DOCX", "PDF" })
        {
            ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "modelo", clock, TimeSpan.FromMinutes(1)).Value!;
            modelo.EnviarParaVerificacao(arquivo, "etag");
            modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), clock.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        }
        return modelo;
    }
}
