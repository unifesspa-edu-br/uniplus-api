namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PrazoDoFormularioResolverTests
{
    [Fact]
    public async Task PrazosAsync_FormularioComPrazoProprio_DevolveFimDeclarado()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        DateTimeOffset fim = DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1);
        cenario.Configuracao.Coleta.Formularios.Single(f => f.Codigo == cenario.Laudo.FormularioCodigo)
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, fim));

        Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> resultado = await cenario.ResolverPrazo().PrazosAsync(cenario.ProcessoId, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value![cenario.Laudo.FormularioCodigo].Fim.Should().Be(fim);
    }

    [Fact]
    public async Task ConferirAsync_PrazoEncerrado_Recusa()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        cenario.Configuracao.Coleta.Formularios.Single(f => f.Codigo == cenario.Laudo.FormularioCodigo)
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1)));
        DomainError? recusa = (await Permissao(cenario, cenario.Rascunho())).RecusaDoPrazo(cenario.Laudo.FormularioCodigo.Valor);
        recusa!.Code.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
    }

    [Fact]
    public async Task ConferirAsync_FormularioInexistente_RecusaComDetalhe()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        CodigoDoFormulario codigo = CodigoDoFormulario.Criar("INEXISTENTE").Value!;
        DomainError? recusa = (await Permissao(cenario, cenario.Rascunho())).RecusaDoPrazo(codigo.Valor);
        recusa!.Message.Should().Be("Este formulário não recebe mais envios.");
        recusa.Code.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
    }
    [Fact]
    public async Task ConferirAsync_FormularioRetiradoDaVersaoDivulgada_RecusaEnvioDaInscricaoAnterior()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = cenario.Rascunho();
        CodigoDoFormulario codigo = cenario.Laudo.FormularioCodigo;
        ConfiguracaoPublicada anterior = cenario.Configuracao;
        anterior.Coleta.FormularioDe(codigo).Should().NotBeNull();
        VersaoConfiguracao divulgada = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(cenario.ProcessoId);
        ConfiguracaoPublicada nova = SemFormulario(anterior, codigo);
        DivulgacaoDeTeste.ConfigurarDivulgada(cenario.Processos, cenario.Codecs, divulgada, nova);
        cenario.Processos.ObterVersaoAtualAsync(cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(divulgada);
        inscricao.Formulario.VersaoFormularioId.Should().Be(cenario.VersaoId).And.NotBe(divulgada.Id);
        nova.Coleta.FormularioDe(codigo).Should().BeNull();
        DomainError? recusa = (await Permissao(cenario, inscricao)).RecusaDoPrazo(codigo.Valor);
        recusa!.Message.Should().Be("Este formulário não recebe mais envios.");
        recusa.Code.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
    }

    [Fact]
    public async Task PrazosAsync_SemVersaoPublicada_Recusa()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        cenario.Processos.ObterVersaoAtualAsync(cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns((VersaoConfiguracao?)null);

        Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> resultado = await cenario.ResolverPrazo().PrazosAsync(cenario.ProcessoId, CancellationToken.None);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        resultado.Error.Message.Should().Be("Processo seletivo não encontrado.");
    }

    private static async Task<PermissaoParaAlterarArquivos> Permissao(CenarioDosDocumentosDaInscricaoDeTeste cenario, Inscricao inscricao) =>
        await cenario.ResolverPermissao().ResolverAsync(inscricao,
            await cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id), DivulgacaoDeTeste.DentroDoPeriodo, CancellationToken.None);

    private static ConfiguracaoPublicada SemFormulario(ConfiguracaoPublicada anterior, CodigoDoFormulario codigo)
    {
        ColetaDeclarada coleta = anterior.Coleta;
        return new ConfiguracaoPublicada(anterior.Cronograma, anterior.Avaliacao, anterior.Vagas, anterior.Exigencias,
            new ColetaDeclarada(coleta.Campos, coleta.GruposColetados, [.. coleta.Formularios.Where(f => f.Codigo != codigo)],
                coleta.TermosExigidos, coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados),
            anterior.DivulgacaoETaxa, anterior.IdentificadorLegivel);
    }

}
