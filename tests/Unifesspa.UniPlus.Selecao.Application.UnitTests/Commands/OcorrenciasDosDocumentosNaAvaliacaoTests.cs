namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class OcorrenciasDosDocumentosNaAvaliacaoTests
{
    private const string Grupo = "DEPENDENTES";
    private const string Pessoa = "pessoa-1";
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact]
    public async Task Avaliar_OcorrenciaRecebidaAindaNaoGravada_NaoPermiteEnviarArquivo()
    {
        Inscricao inscricao = _cenario.Rascunho();
        DocumentoDaInscricaoDto documento = await Avaliar(inscricao, CorrecoesVazias(inscricao), Pessoa);

        documento.Acoes.PodeEnviarArquivo.Should().BeFalse();
        (await _cenario.Iniciar(_cenario.Certidao, Pessoa)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida);
    }

    [Fact]
    public async Task Avaliar_OcorrenciaGravada_PermiteEnviarArquivo()
    {
        Inscricao inscricao = _cenario.Rascunho(Pessoa);
        DocumentoDaInscricaoDto documento = await Avaliar(inscricao, CorrecoesVazias(inscricao), Pessoa);

        documento.Acoes.PodeEnviarArquivo.Should().BeTrue();
        (await _cenario.Iniciar(_cenario.Certidao, Pessoa)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Avaliar_MembroNovoEmGrupoVazioDepoisDoEnvio_HabilitaAnexo()
    {
        Inscricao enviada = _cenario.ComFormularioEnviado();

        DocumentoDaInscricaoDto documento = await Avaliar(enviada, CorrecoesDoFormularioDaCertidao(enviada), Pessoa);

        documento.Acoes.PodeEnviarArquivo.Should().BeTrue();
    }

    [Fact]
    public async Task Avaliar_GrupoForaDosFormulariosDaVersao_NaoPermiteEnviarArquivo()
    {
        Inscricao enviada = _cenario.ComFormularioEnviado();
        _cenario.TirarOGrupoDaInscricaoNaVersaoDela();

        DocumentoDaInscricaoDto documento = await Avaliar(enviada, CorrecoesDoFormularioDaCertidao(enviada), Pessoa);

        documento.Acoes.PodeEnviarArquivo.Should().BeFalse();
        (await _cenario.Iniciar(_cenario.Certidao, Pessoa)).Errors.Select(e => e.Error.Code)
            .Should().Equal(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
    }

    private async Task<DocumentoDaInscricaoDto> Avaliar(Inscricao inscricao, CorrecoesDaInscricao correcoes, string ocorrencia)
    {
        ContextoDaVersaoFixada contexto = await _cenario.ContextoAsync();
        PermissaoParaAlterarArquivos permissao = await _cenario.ResolverPermissao().ResolverAsync(inscricao, correcoes, DivulgacaoDeTeste.DentroDoPeriodo, CancellationToken.None);
        ArquivosDaInscricao arquivos = ArquivosDaInscricao.Criar(new Dictionary<Guid, IDocumentoDaInscricao>(), [], correcoes, new Dictionary<Guid, string>(), permissao);
        Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> grupos = new(StringComparer.Ordinal)
        { [Grupo] = [new OcorrenciaRespondida(ocorrencia, new Dictionary<string, JsonElement>())] };
        PreparacaoDaAvaliacaoDaInscricao preparacao = new(Substitute.For<IConferenciaEnderecoGeo>());
        Result<ResultadoDaAvaliacaoDaInscricao> resultado = await preparacao.AvaliarAsync(inscricao, contexto, new Dictionary<string, JsonElement>(), grupos,
            new EnvioDasRespostas(DivulgacaoDeTeste.DentroDoPeriodo, TimeZoneInfo.Utc), arquivos, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        AvaliacaoDaInscricaoDto resposta = AvaliacaoDaInscricaoDto.De(resultado.Value!, contexto.Configuracao.Fases,
            [], contexto, Substitute.For<IEnderecoNoAcervoPublico>(), permissao);
        return resposta.Documentos.Fases.SelectMany(f => f.Documentos).Single(d => d.ExigenciaId == _cenario.Certidao.Id && d.OcorrenciaId == ocorrencia);
    }

    private static CorrecoesDaInscricao CorrecoesVazias(Inscricao inscricao) =>
        new(inscricao.Id, new Dictionary<string, Guid>(StringComparer.Ordinal), []);

    private CorrecoesDaInscricao CorrecoesDoFormularioDaCertidao(Inscricao inscricao) =>
        new(inscricao.Id, new Dictionary<string, Guid>(StringComparer.Ordinal) { [_cenario.Certidao.FormularioCodigo.Valor] = Guid.NewGuid() }, []);
}
