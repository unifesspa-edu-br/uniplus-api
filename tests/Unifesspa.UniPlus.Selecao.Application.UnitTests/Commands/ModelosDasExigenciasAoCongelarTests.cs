namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ModelosDasExigenciasAoCongelarTests
{
    [Fact]
    public void Montar_TipoComModelo_CopiaDadosEOrdemDosArquivos()
    {
        DocumentoExigido exigencia = Exigencia(Guid.NewGuid());
        ModeloDeDocumentoAtivoView modelo = Modelo(exigencia.TipoDocumentoOrigemId);
        IReadOnlyDictionary<Guid, ModeloDaExigencia> resultado = ModelosDasExigenciasAoCongelar.Montar([exigencia], [modelo]);
        resultado[exigencia.Id].ModeloId.Should().Be(modelo.Id);
        resultado[exigencia.Id].Nome.Should().Be(modelo.Nome);
        resultado[exigencia.Id].Arquivos.Select(a => (a.Formato, a.TamanhoBytes, a.HashSha256, a.ChaveNoAcervo))
            .Should().Equal(modelo.Arquivos.Select(a => (a.Formato, a.TamanhoBytes, a.HashSha256, a.ChaveNoAcervoPublico)));
    }

    [Fact]
    public void Montar_TipoSemModelo_NaoIncluiExigencia()
    {
        DocumentoExigido exigencia = Exigencia(Guid.NewGuid());
        ModelosDasExigenciasAoCongelar.Montar([exigencia], [Modelo(Guid.NewGuid())]).Should().BeEmpty();
    }

    [Fact]
    public void Montar_DuasExigenciasDoMesmoTipo_CongelaModeloEmAmbas()
    {
        Guid tipo = Guid.NewGuid();
        DocumentoExigido primeira = Exigencia(tipo);
        DocumentoExigido segunda = Exigencia(tipo);
        ModeloDeDocumentoAtivoView modelo = Modelo(tipo);
        IReadOnlyDictionary<Guid, ModeloDaExigencia> resultado = ModelosDasExigenciasAoCongelar.Montar([primeira, segunda], [modelo]);
        resultado.Keys.Should().BeEquivalentTo([primeira.Id, segunda.Id]);
        resultado.Values.Select(m => m.ModeloId).Should().Equal(modelo.Id, modelo.Id);
    }

    [Fact]
    public async Task LerAsync_ComExigencia_LeModelosUmaVez()
    {
        ApoioDosDocumentosExigidos.CenarioDaExigencia cenario = ApoioDosDocumentosExigidos.ProcessoComUmaFase();
        (await cenario.DefinirAsync(cenario.ItemGeral())).IsSuccess.Should().BeTrue();
        ServicosDoCongelamentoDeTeste servicos = new();
        ModeloDeDocumentoAtivoView modelo = Modelo(cenario.TipoDocumentoId);
        servicos.ModelosAtivos.ListarAtivosComArquivoNoAcervoAsync(Arg.Any<CancellationToken>()).Returns([modelo]);
        CatalogoVivo catalogo = await servicos.Catalogos().LerAsync(cenario.Processo, default);
        catalogo.ModelosAtivos.Should().Equal(modelo);
        await servicos.ModelosAtivos.Received(1).ListarAtivosComArquivoNoAcervoAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LerAsync_SemExigencia_NaoLeModelos()
    {
        ApoioDosDocumentosExigidos.CenarioDaExigencia cenario = ApoioDosDocumentosExigidos.ProcessoComUmaFase();
        ServicosDoCongelamentoDeTeste servicos = new();
        CatalogoVivo catalogo = await servicos.Catalogos().LerAsync(cenario.Processo, default);
        catalogo.ModelosAtivos.Should().BeEmpty();
        await servicos.ModelosAtivos.DidNotReceive().ListarAtivosComArquivoNoAcervoAsync(Arg.Any<CancellationToken>());
    }

    private static DocumentoExigido Exigencia(Guid tipo) => DocumentoExigidoDeTeste.Novo().ComTipoDeOrigem(tipo).Criar().Value!;

    private static ModeloDeDocumentoAtivoView Modelo(Guid tipo) => new(Guid.NewGuid(), tipo, "Modelo", [
        new(FormatoDoArquivoDoModelo.Docx, 11, "hash1", "chave1"),
        new(FormatoDoArquivoDoModelo.Pdf, 22, "hash2", "chave2"),
    ]);
}
