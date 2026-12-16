namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class ReinclusoesDaRetificacaoTests
{
    [Fact]
    public async Task LerAsync_SemMudancaNasExigenciasOuInclusaoDeFormulario_NaoLeVersoes()
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), ServicosDoCongelamentoDeTeste.EsquemaVazio());
        ReinclusoesDaRetificacao servico = new(new ExigenciasEFormulariosJaPublicados(repositorio, Substitute.For<IRegistroCodecsEnvelope>()), comparacao);
        DocumentoDaRetificacao documento = new(AlteracoesDoDocumento.Nenhuma, new([], []), DeclaracoesDoDocumentoLidas.De(new JsonObject()), new JsonObject());
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(Guid.NewGuid(), new DocumentoCongelado([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64)), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        Unifesspa.UniPlus.Kernel.Results.Result<ReinclusoesLidas> resultado = await servico.LerAsync(documento, versao, versao.ProcessoSeletivoId, CancellationToken.None);
        resultado.Value!.Documento.Should().BeSameAs(documento);
        resultado.Value.Exigencias.Should().BeEmpty();
        await repositorio.DidNotReceive().ObterVersoesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task AplicarAsync_FormularioReincluidoAlterado_DevolveCampoAlterado()
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        VersaoConfiguracao antiga = PublicacaoDeTeste.Publicar(processo);
        VersaoConfiguracao atual = VersaoConfiguracao.Suceder(antiga, new DocumentoCongelado([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64)), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        FormularioProcesso formulario = new MontagemDeProjecaoDoFormulario.Cenario().Inscricao;
        (AplicacaoDoDocumentoDaRetificacao servico, ComparacaoComAVersaoBase comparacao) = Servico(processo, antiga, formulario);
        JsonObject enviado = Documento(formulario.Codigo.Valor, "Y");
        DocumentoDaRetificacao documento = new(comparacao.Comparar(atual, enviado), new([], []), DeclaracoesDoDocumentoLidas.De(enviado), enviado);
        Result<DocumentoAplicado> resultado = await servico.AplicarAsync(documento, atual, processo, new InstanteDoComando(DateTimeOffset.UnixEpoch, DateOnly.FromDateTime(DateTime.UnixEpoch)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Alteracoes.Itens.Should().Contain(item => item.Tipo == TipoDaAlteracao.CampoAlterado && item.Ponteiro == "/formularios/0/titulo");
    }

    private static (AplicacaoDoDocumentoDaRetificacao, ComparacaoComAVersaoBase) Servico(ProcessoSeletivo processo, VersaoConfiguracao antiga, FormularioProcesso formulario)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterVersoesAsync(processo.Id, Arg.Any<CancellationToken>()).Returns([antiga]);
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(call => Result<JsonObject>.Success(
            Documento(formulario.Codigo.Valor, call.Arg<VersaoPublicada>().Numero == antiga.NumeroVersao ? "X" : null)));
        ComparacaoComAVersaoBase comparacao = new(projecao, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave());
        CenarioDoRascunho cadastros = new();
        AplicacaoDoDocumentoDaRetificacao servico = new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados),
            new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados), new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(repositorio, CodecsComFormulario(antiga, formulario)), comparacao), comparacao);
        return (servico, comparacao);
    }

    private static JsonObject Documento(string codigo, string? titulo) => new() { ["formularios"] = titulo is null ? new JsonArray() : new JsonArray(new JsonObject { ["codigo"] = codigo, ["titulo"] = titulo }) };

    private static IRegistroCodecsEnvelope CodecsComFormulario(VersaoConfiguracao versao, FormularioProcesso formulario)
    {
        EnvelopeReidratado envelope = CodecsDeTeste.QueReidrataSemTiposDeAto().Reidratar(versao).Value!;
        ConfiguracaoPublicada original = envelope.Configuracao;
        ConfiguracaoPublicada configuracao = new(original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias,
            new ColetaDeclarada([], [], [formulario], [], [], [], null), original.DivulgacaoETaxa, original.IdentificadorLegivel);
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new EnvelopeReidratado(configuracao, envelope.Dados,
            envelope.HashDocumento, envelope.FusoHorario, envelope.Retificacao, envelope.Conformidade, envelope.DadosDeCatalogo)));
        return codecs;
    }

}
