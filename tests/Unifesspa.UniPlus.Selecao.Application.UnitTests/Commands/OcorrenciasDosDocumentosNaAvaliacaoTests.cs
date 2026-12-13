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
    public async Task Avaliar_OcorrenciaGravadaNaCorrecao_PermiteEnviarArquivo()
    {
        Inscricao inscricao = InscricaoEnviada();
        CorrecoesDaInscricao correcoes = CorrecoesComPessoa(inscricao);
        DocumentoDaInscricaoDto documento = await Avaliar(inscricao, correcoes, Pessoa);

        documento.Acoes.PodeEnviarArquivo.Should().BeTrue();
        (await _cenario.Iniciar(_cenario.Certidao, Pessoa)).IsSuccess.Should().BeTrue();
    }

    private async Task<DocumentoDaInscricaoDto> Avaliar(Inscricao inscricao, CorrecoesDaInscricao correcoes, string ocorrencia)
    {
        ContextoDaVersaoFixada contexto = ComGrupo(await _cenario.ContextoAsync());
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

    private static ContextoDaVersaoFixada ComGrupo(ContextoDaVersaoFixada contexto)
    {
        DefinicaoFormulario original = contexto.Configuracao.Definicao;
        DefinicaoGrupo grupo = new(Grupo, null, Obrigatoriedade.Sempre, 0, 3, [], incluiCandidato: false);
        DefinicaoPagina pagina = new("PESSOAS", null, [], [grupo]);
        DefinicaoFormulario definicao = new([.. original.Paginas, pagina], original.Termos, original.Derivacoes, original.Agregados);
        ConfiguracaoAvaliavel configuracao = contexto.Configuracao with { Definicao = definicao };
        return contexto with { Configuracao = configuracao };
    }

    private static CorrecoesDaInscricao CorrecoesVazias(Inscricao inscricao) =>
        new(inscricao.Id, new Dictionary<string, Guid>(StringComparer.Ordinal), []);

    private Inscricao InscricaoEnviada()
    {
        Inscricao rascunho = _cenario.Rascunho();
        string codigo = _cenario.Certidao.FormularioCodigo.Valor;
        FormulariosDasRespostas formularios = new([], [new(Grupo, codigo)], [new(codigo, "INSCRICAO")]);
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(rascunho.Formulario.VersaoFormularioId,
            rascunho.Formulario.Preenchimento, new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), formularios);
        Inscricao enviada = Inscricao.Reidratar(rascunho.Id, rascunho.ProcessoSeletivoId, rascunho.Titular,
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, null, CancelamentoDaInscricao.Reidratar(null, null, null)),
            formulario, rascunho.Revisao, new DatasDeGravacaoDaInscricao(default, null));
        _cenario.Consultas.ConfigurarLeituraDoDono(enviada);
        return enviada;
    }

    private CorrecoesDaInscricao CorrecoesComPessoa(Inscricao inscricao)
    {
        string codigo = _cenario.Certidao.FormularioCodigo.Valor;
        CorrecoesDaInscricao correcoes = new(inscricao.Id, new Dictionary<string, Guid> { [codigo] = Guid.NewGuid() }, []);
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(StringComparer.Ordinal)
        { [Grupo] = [new OcorrenciaDeGrupoInscricao(Pessoa, new Dictionary<string, JsonElement>())] };
        FormularioDaInscricao original = inscricao.Formulario;
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(original.Preenchimento.Opcoes, original.Preenchimento.Respostas, grupos, []);
        FormularioDaInscricao corrigido = FormularioDaInscricao.Reidratar(original.VersaoFormularioId, preenchimento,
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), original.FormulariosDasRespostas);
        correcoes.Distribuir(corrigido, original);
        _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(correcoes);
        return correcoes;
    }
}
