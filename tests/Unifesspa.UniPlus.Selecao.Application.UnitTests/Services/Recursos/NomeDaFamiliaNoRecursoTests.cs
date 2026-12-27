namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

public sealed class NomeDaFamiliaNoRecursoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObterFormulario_NomeInformado_MostraONome(bool identificador)
    {
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: new HabilitacaoDoRecurso(nomeIdentificador: identificador));

        FormularioDoRecursoDto formulario = (await cenario.Recurso.ObterFormulario()).Value!;

        formulario.DocumentosNaoAceitos.Single(d => d.OcorrenciaId == HabilitacaoDoRecurso.PrimeiraPessoa)
            .PessoaDaFamilia.Should().Be(HabilitacaoDoRecurso.NomeInventado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Apresentar_NomeInformado_NaoIncluiONomeNaRecusa(bool identificador)
    {
        HabilitacaoDoRecurso habilitacao = new(nomeIdentificador: identificador);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);

        Result<RecursoRecebidoDto> resposta = await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        resposta.Errors.Select(e => e.Error.Message).Should().Contain(m => m.Contains("Integrante 1", StringComparison.Ordinal));
        resposta.Errors.Select(e => e.Error.Message).Should().NotContain(m => m.Contains(HabilitacaoDoRecurso.NomeInventado, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Titulos_NomeIdentificadorParaUnidade_MostraIntegrante()
    {
        HabilitacaoDoRecurso habilitacao = new(nomeIdentificador: true);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        ResultadoRecorrivel resultado = await cenario.Recurso.ResultadoAsync();
        ConfiguracaoVigente versao = await cenario.Recurso.DocumentosAReenviar.VersaoDaChamadaAsync(resultado, CancellationToken.None);
        IntegrantesDaFamiliaNaChamada integrantes = new(habilitacao.Convocacoes, habilitacao.Envios, habilitacao.Comprovantes);

        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> titulos = await integrantes
            .TitulosAsync(cenario.Recurso.Inscricao.Id, habilitacao.ChamadaId, versao, VisaoDoComprovante.Unidade, CancellationToken.None);

        titulos[(HabilitacaoDoRecurso.Grupo, HabilitacaoDoRecurso.PrimeiraPessoa)].Should().Be("Integrante 1");
    }

    [Theory]
    [InlineData(TipoMotivoDeDecisao.Heteroidentificacao, true)]
    [InlineData(TipoMotivoDeDecisao.Heteroidentificacao, false)]
    [InlineData(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial, true)]
    [InlineData(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial, false)]
    public async Task Titulos_BancaQueNaoAnalisaDocumentos_MostraIntegrante(TipoMotivoDeDecisao tipo, bool identificador)
    {
        HabilitacaoDoRecurso habilitacao = new(nomeIdentificador: identificador);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        ResultadoRecorrivel resultado = await cenario.Recurso.ResultadoAsync();
        ConfiguracaoVigente versao = await cenario.Recurso.DocumentosAReenviar.VersaoDaChamadaAsync(resultado, CancellationToken.None);
        IntegrantesDaFamiliaNaChamada integrantes = new(habilitacao.Convocacoes, habilitacao.Envios, habilitacao.Comprovantes);

        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> titulos = await integrantes.TitulosAsync(
            cenario.Recurso.Inscricao.Id, habilitacao.ChamadaId, versao, PessoasDosDocumentosDoRecurso.VisaoDosFamiliares(tipo),
            CancellationToken.None);

        titulos[(HabilitacaoDoRecurso.Grupo, HabilitacaoDoRecurso.PrimeiraPessoa)].Should().Be("Integrante 1");
    }

    [Fact]
    public async Task ObterComprovante_NomeIdentificador_MostraONome()
    {
        HabilitacaoDoRecurso habilitacao = new(nomeIdentificador: true);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.Identidade, null);
        Guid arquivo = await EnviarAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.SegundaPessoa);
        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise))).Errors.Should().BeEmpty();

        ComprovanteDoRecursoDto comprovante = (await cenario.Recurso.ObterComprovante(1)).Value!;

        comprovante.Documentos.Single(d => d.ArquivoId == arquivo).PessoaDaFamilia
            .Should().Be(HabilitacaoDoRecurso.NomeInventado);
    }

    private static async Task<Guid> EnviarAsync(CenarioDosDocumentosDoRecurso cenario, Guid exigencia, string? pessoa)
    {
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> iniciado = await cenario.Iniciar(exigencia, ocorrencia: pessoa);
        iniciado.Errors.Should().BeEmpty();
        (await cenario.Confirmar(iniciado.Value!.ArquivoId)).Resposta.Errors.Should().BeEmpty();
        return iniciado.Value.ArquivoId;
    }
}
