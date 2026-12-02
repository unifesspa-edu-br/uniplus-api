namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EnvioDeDocumentoNaCorrecaoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact]
    public async Task Iniciar_FormularioEnviado_CriaDocumentoDaCorrecao()
    {
        Inscricao inscricao = InscricaoEnviada();
        ConfigurarCorrecoes(inscricao);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Laudo);
        resultado.IsSuccess.Should().BeTrue();
        await _cenario.Documentos.Received(1).AdicionarArquivoAsync(
            Arg.Is<ArquivoDaApresentacao>(a => a.ApresentacaoDaCorrecaoPendenteId == resultado.Value!.ApresentacaoId && a.ApresentacaoId == null), Arg.Any<CancellationToken>());
        await _cenario.Correcoes.Received(1).GravarAsync(Arg.Any<CorrecoesDaInscricao>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Iniciar_ApresentacaoEnviada_UsaDocumentoDaCorrecaoExistente()
    {
        Inscricao inscricao = InscricaoEnviada();
        CorrecoesDaInscricao correcoes = ConfigurarCorrecoes(inscricao);
        CorrecaoPendente correcao = correcoes.DoFormulario(_cenario.Laudo.FormularioCodigo.Valor, inscricao.Formulario);
        ApresentacaoDaCorrecaoPendente destino = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, _cenario.Laudo, null);
        ApresentacaoDeDocumento enviada = ApresentacaoDeDocumento.Criar(inscricao.Id, correcao.PreenchimentoId, _cenario.Laudo, null, null).Value!;
        _cenario.Documentos.ObterApresentacaoAsync(enviada.Id, Arg.Any<CancellationToken>()).Returns(enviada);
        _cenario.Documentos.ObterDocumentoDaCorrecaoAsync(correcao.Id, _cenario.Laudo.Id, null, Arg.Any<CancellationToken>()).Returns(destino);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Laudo, apresentacaoId: enviada.Id);
        resultado.Value!.ApresentacaoId.Should().Be(destino.Id);
        await _cenario.Documentos.DidNotReceive().AdicionarDocumentoDaCorrecaoAsync(Arg.Any<ApresentacaoDaCorrecaoPendente>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Iniciar_ApresentacaoDaCorrecao_ReutilizaDocumento(string? membro)
    {
        Inscricao inscricao = InscricaoEnviada();
        CorrecoesDaInscricao correcoes = ConfigurarCorrecoes(inscricao);
        CorrecaoPendente correcao = correcoes.DoFormulario(_cenario.Laudo.FormularioCodigo.Valor, inscricao.Formulario);
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, _cenario.Laudo, null);
        _cenario.Documentos.ListarDocumentosDaCorrecaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([documento]);
        _cenario.Documentos.ObterDocumentoDaCorrecaoAsync(correcao.Id, _cenario.Laudo.Id, null, Arg.Any<CancellationToken>()).Returns(documento);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Laudo, membro, documento.Id);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.ApresentacaoId.Should().Be(documento.Id);
    }

    [Fact]
    public async Task Iniciar_InscricaoCancelada_NaoLeCorrecoes()
    {
        Inscricao inscricao = InscricaoEnviada();
        inscricao.Cancelar(null, "titular", DateTimeOffset.UnixEpoch, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        (await _cenario.Iniciar(_cenario.Laudo)).IsFailure.Should().BeTrue();
        await _cenario.Correcoes.DidNotReceiveWithAnyArgs().ObterDaInscricaoAsync(default, default);
    }

    [Fact]
    public async Task Iniciar_PessoaSomenteNaCorrecao_Aceita()
    {
        Inscricao inscricao = InscricaoEnviada();
        CorrecoesDaInscricao correcoes = ConfigurarCorrecoes(inscricao);
        FormularioDaInscricao comPessoa = FormularioComPessoa(inscricao.Formulario);
        correcoes.Distribuir(comPessoa, inscricao.Formulario);
        (await _cenario.Iniciar(_cenario.Certidao, "pessoa-1")).IsSuccess.Should().BeTrue();
    }

    private Inscricao InscricaoEnviada()
    {
        Inscricao rascunho = _cenario.Rascunho();
        string codigo = _cenario.Certidao.FormularioCodigo.Valor;
        FormulariosDasRespostas formularios = new([], [new KeyValuePair<string, string>("DEPENDENTES", codigo)], [new KeyValuePair<string, string>(codigo, "INSCRICAO")]);
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(rascunho.Formulario.VersaoFormularioId,
            rascunho.Formulario.Preenchimento, new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), formularios);
        Inscricao enviada = Inscricao.Reidratar(rascunho.Id, rascunho.ProcessoSeletivoId, rascunho.Titular,
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, null, CancelamentoDaInscricao.Reidratar(null, null, null)),
            formulario, rascunho.Revisao, new DatasDeGravacaoDaInscricao(default, null));
        _cenario.Inscricoes.ObterUltimaPorProcessoECpfAsync(_cenario.ProcessoId, _cenario.Dono, Arg.Any<CancellationToken>()).Returns(enviada);
        return enviada;
    }

    private CorrecoesDaInscricao ConfigurarCorrecoes(Inscricao inscricao)
    {
        Dictionary<string, Guid> preenchimentos = new(StringComparer.Ordinal) { [_cenario.Laudo.FormularioCodigo.Valor] = Guid.NewGuid() };
        CorrecoesDaInscricao correcoes = new(inscricao.Id, preenchimentos, []);
        _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(correcoes);
        return correcoes;
    }

    private static FormularioDaInscricao FormularioComPessoa(FormularioDaInscricao formulario)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(StringComparer.Ordinal)
        { ["DEPENDENTES"] = [new OcorrenciaDeGrupoInscricao("pessoa-1", new Dictionary<string, JsonElement>())] };
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(formulario.Preenchimento.Opcoes, formulario.Preenchimento.Respostas, grupos, []);
        return FormularioDaInscricao.Reidratar(formulario.VersaoFormularioId, preenchimento, new Dictionary<string, JsonElement>(),
            new Dictionary<string, DefinicaoDaResposta>(), formulario.FormulariosDasRespostas);
    }
}
