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
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class ReinclusoesDaRetificacaoCombinadasTests
{
    [Fact]
    public async Task LerAsync_ExigenciaEFormularioReincluidosAlterados_PreservaDuasDiferencasELeVersoesUmaVez()
    {
        Cenario cenario = new();
        Result<ReinclusoesLidas> resultado = await cenario.Reinclusoes.LerAsync(cenario.Documento, cenario.Atual, cenario.Processo.Id, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        VerificarDiferencas(resultado.Value!.Documento.Alteracoes);
        await cenario.Repositorio.Received(1).ObterVersoesAsync(cenario.Processo.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AplicarAsync_ExigenciaEFormularioReincluidosAlterados_PreservaDuasDiferencasELeVersoesUmaVez()
    {
        Cenario cenario = new();
        CenarioDoRascunho cadastros = new();
        AplicacaoDoDocumentoDaRetificacao aplicacao = new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados),
            new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados), cenario.Reinclusoes, cenario.Comparacao);
        Result<DocumentoAplicado> resultado = await aplicacao.AplicarAsync(cenario.Documento, cenario.Atual, cenario.Processo,
            new InstanteDoComando(DateTimeOffset.UnixEpoch, DateOnly.FromDateTime(DateTime.UnixEpoch)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        VerificarDiferencas(resultado.Value!.Alteracoes);
        await cenario.Repositorio.Received(1).ObterVersoesAsync(cenario.Processo.Id, Arg.Any<CancellationToken>());
    }

    private static void VerificarDiferencas(AlteracoesDoDocumento alteracoes)
    {
        alteracoes.Itens.Should().Contain(item => item.Tipo == TipoDaAlteracao.CampoAlterado && item.Ponteiro == "/documentosExigidos/exigencias/0/obrigatorio");
        alteracoes.Itens.Should().Contain(item => item.Tipo == TipoDaAlteracao.CampoAlterado && item.Ponteiro == "/formularios/0/titulo");
    }

    private sealed class Cenario
    {
        public ProcessoSeletivo Processo { get; } = PublicacaoDeTeste.NovoProcessoConforme();
        public VersaoConfiguracao Atual { get; }
        public IProcessoSeletivoRepository Repositorio { get; } = Substitute.For<IProcessoSeletivoRepository>();
        public ComparacaoComAVersaoBase Comparacao { get; }
        public ReinclusoesDaRetificacao Reinclusoes { get; }
        public DocumentoDaRetificacao Documento { get; }

        public Cenario()
        {
            VersaoConfiguracao antiga = PublicacaoDeTeste.Publicar(Processo);
            Atual = VersaoConfiguracao.Suceder(antiga, new DocumentoCongelado([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64)), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
            DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().Criar().Value!;
            FormularioProcesso formulario = new MontagemDeProjecaoDoFormulario.Cenario().Inscricao;
            Repositorio.ObterVersoesAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns([antiga]);
            IRegistroCodecsEnvelope codecs = Codecs(antiga, exigencia, formulario);
            IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
            projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(call => Result<JsonObject>.Success(
                Projetar(exigencia.Chave.Valor, formulario.Codigo.Valor, call.Arg<VersaoPublicada>().Numero == antiga.NumeroVersao, true)));
            Comparacao = new(projecao, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave());
            Reinclusoes = new(new ExigenciasEFormulariosJaPublicados(Repositorio, codecs), Comparacao);
            JsonObject enviado = Projetar(exigencia.Chave.Valor, formulario.Codigo.Valor, true, false);
            Documento = new(Comparacao.Comparar(Atual, enviado), new([], []), DeclaracoesDoDocumentoLidas.De(enviado), enviado);
        }

        private static JsonObject Projetar(string chave, string codigo, bool incluir, bool original) => new()
        {
            ["documentosExigidos"] = new JsonObject { ["exigencias"] = incluir ? new JsonArray(new JsonObject { ["chave"] = chave, ["obrigatorio"] = original }) : new JsonArray() },
            ["formularios"] = incluir ? new JsonArray(new JsonObject { ["codigo"] = codigo, ["titulo"] = original ? "X" : "Y" }) : new JsonArray(),
        };

        private static IRegistroCodecsEnvelope Codecs(VersaoConfiguracao versao, DocumentoExigido exigencia, FormularioProcesso formulario)
        {
            EnvelopeReidratado envelope = CodecsDeTeste.QueReidrataSemTiposDeAto().Reidratar(versao).Value!;
            ConfiguracaoPublicada original = envelope.Configuracao;
            ConfiguracaoPublicada configuracao = new(original.Cronograma, original.Avaliacao, original.Vagas, new ExigenciasDeclaradas([exigencia], []),
                new ColetaDeclarada([], [], [formulario], [], [], [], null), original.DivulgacaoETaxa, original.IdentificadorLegivel);
            IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
            codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new EnvelopeReidratado(configuracao, envelope.Dados,
                envelope.HashDocumento, envelope.FusoHorario, envelope.Retificacao, envelope.Conformidade, envelope.DadosDeCatalogo)));
            return codecs;
        }
    }
}
