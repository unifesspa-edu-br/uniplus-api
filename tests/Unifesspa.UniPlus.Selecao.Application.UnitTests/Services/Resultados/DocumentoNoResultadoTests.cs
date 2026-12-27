namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Resultados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DocumentoNoResultadoTests
{
    private readonly ConfiguracaoVigente _versao = Versao();
    private readonly Guid _motivo = Guid.NewGuid();

    [Fact]
    public void Documento_DaPessoaCandidata_RetornaExigenciaSemPessoa()
    {
        DocumentoNoResultadoDto? documento = Descrever(HabilitacaoDoRecurso.Identidade, null, new Dictionary<(string, string), string>());
        documento.Should().BeEquivalentTo(new DocumentoNoResultadoDto("Documento de identidade", null));
    }

    [Fact]
    public void Documento_DeFamiliar_RetornaTituloDaPessoa()
    {
        Dictionary<(string, string), string> titulos = new() { [(HabilitacaoDoRecurso.Grupo, HabilitacaoDoRecurso.PrimeiraPessoa)] = "Pessoa da família 1" };
        DocumentoNoResultadoDto? documento = Descrever(HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa, titulos);
        documento.Should().BeEquivalentTo(new DocumentoNoResultadoDto("Comprovante de renda da família", "Pessoa da família 1"));
    }

    [Fact]
    public void Documento_DoisDocumentosComMesmoMotivo_PreservaCadaExigencia()
    {
        DocumentoNoResultadoDto? primeiro = Descrever(HabilitacaoDoRecurso.Identidade, null, new Dictionary<(string, string), string>());
        DocumentoNoResultadoDto? segundo = Descrever(HabilitacaoDoRecurso.Residencia, null, new Dictionary<(string, string), string>());
        primeiro!.Exigencia.Should().Be("Documento de identidade");
        segundo!.Exigencia.Should().Be("Comprovante de residência");
    }

    [Fact]
    public void Documento_MotivoSemDocumento_RetornaNulo()
    {
        HabilitacaoDaInscricao.Documento(new(_motivo, [], null), Guid.NewGuid(), _versao, new Dictionary<(string, string), string>()).Should().BeNull();
    }

    [Fact]
    public void Documento_ExigenciaAusente_AnunciaErroSemDadosDaPessoa()
    {
        Action descrever = () => Descrever(Guid.NewGuid(), null, new Dictionary<(string, string), string>());
        descrever.Should().Throw<InvalidOperationException>().WithMessage("O documento do parecer não pôde ser identificado.");
    }

    private DocumentoNoResultadoDto? Descrever(Guid exigencia, string? ocorrencia, IReadOnlyDictionary<(string, string), string> titulos)
    {
        ConteudoDoItemDoParecer conteudo = new(Guid.NewGuid(), ResultadoDoItemDoParecer.NaoAceito, _motivo, [], null, new(0, null))
        { DataDeEmissao = null, DataDeVencimento = null };
        ItemDoParecerPublicado item = new(exigencia, ocorrencia, conteudo);
        return HabilitacaoDaInscricao.Documento(new(_motivo, [], null, item), Guid.NewGuid(), _versao, titulos);
    }

    private static ConfiguracaoVigente Versao()
    {
        CenarioDosResultados cenario = new();
        EnvelopeReidratado lido = new HabilitacaoDoRecurso().Reidratar(cenario.Versao).Value!;
        return new(cenario.Versao.Id, 1, lido.Configuracao, lido.Dados, new Dictionary<string, TipoDeAtoCongelado>(),
            new Dictionary<string, DadoDerivadoCongelado>(), lido);
    }
}
