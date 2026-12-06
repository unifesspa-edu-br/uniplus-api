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
        IReadOnlyList<ModeloPublicoDto> resultado = await ListarModelosPublicosHandler.Handle(new(), repositorio, acervo, default);
        ConferirResultado(resultado);
        await repositorio.Received(1).ObterTiposAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids =>
            ids.Count == 2 && ids.Contains(primeiro.Id) && ids.Contains(segundo.Id)), default);
    }

    private static void ConferirResultado(IReadOnlyList<ModeloPublicoDto> resultado)
    {
        resultado.Select(m => m.TipoDeDocumento).Should().Equal("Alfa", "Zulu");
        resultado.Select(m => m.CodigoDoTipoDeDocumento).Should().Equal("RG", "DOCUMENTO");
        resultado[0].Nome.Should().Be("Modelo");
        resultado[0].Descricao.Should().Be("Descrição");
        resultado[0].Arquivos.Select(a => a.Formato).Should().Equal("PDF", "DOCX");
        resultado[0].Arquivos[0].TamanhoEmBytes.Should().Be(42);
        resultado[0].Arquivos[0].Endereco.AbsoluteUri.Should().EndWith("/hash.pdf");
    }

    private static TipoDocumento Tipo(string codigo, string nome) => TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(
        codigo, nome, null, "IDENTIFICACAO", null, null, null, ClassificacaoDeProtecao.Pessoal,
        "Comprovação documental.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    private static ModeloDeDocumento Modelo(Guid tipoId)
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", "Descrição", tipoId)).Value!;
        TimeProvider clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        foreach (string formato in new[] { "DOCX", "PDF" })
        {
            ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "modelo", clock, TimeSpan.FromMinutes(1)).Value!;
            modelo.RegistrarConfirmacao(arquivo, 42, "hash", clock);
        }
        return modelo;
    }
}
