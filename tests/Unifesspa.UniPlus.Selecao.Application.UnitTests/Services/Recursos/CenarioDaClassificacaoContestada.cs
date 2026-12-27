namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O recurso contra a classificação de uma das pessoas de <see cref="CenarioDaConsultaDosPareceres"/>, com o ato de resultado que
/// publicou o cálculo e abriu o prazo.
/// </summary>
internal sealed class CenarioDaClassificacaoContestada
{
    internal readonly IPublicacoesDoCalculoRepository Publicacoes = Substitute.For<IPublicacoesDoCalculoRepository>();

    internal CenarioDoParecerDaClassificacao Banca { get; private init; } = null!;

    /// <summary>A resposta como a API a escreve; a montagem guarda nela o que decidiu mostrar.</summary>
    internal RespostaDaApiDeTeste Resposta { get; } = new();

    internal Guid AtoQueAbriuOPrazo { get; private set; } = Guid.CreateVersion7();

    internal static async Task<CenarioDaClassificacaoContestada> CriarAsync(bool comCalculoPublicado = true)
    {
        CenarioDaClassificacaoContestada cenario = new()
        {
            Banca = (await CenarioDaConsultaDosPareceres.CriarComPareceresAsync()).Parecer,
        };
        if (comCalculoPublicado) { cenario.PublicarOCalculo(); }

        return cenario;
    }

    internal async Task<ResultadoContestadoParaABancaDto> ContestadoAsync(int pessoa)
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(Banca.ProcessoId, Banca.Pessoas[pessoa],
            RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao, CenarioDoParecerDaClassificacao.Instante);
        RecursoAbertoPelaBanca aberto = new(julgamento, DecisaoDeAcessoDeTeste.Permitida(PermissaoSelecao.RecursosJulgar.Requisito));

        return (await Montagem().MontarAsync(aberto, AtoQueAbriuOPrazo, CancellationToken.None)).ValorEsperado();
    }

    private MontagemDoResultadoContestadoDaClassificacao Montagem() => new(
        Publicacoes, Banca.Calculos, new ConfiguracaoVigenteDoProcesso(Banca.Processos, Banca.Codecs), Banca.Pareceres, Banca.Motivos,
        Banca.Cifrador, Resposta.Decisoes);

    /// <summary>A montagem de um processo em que nenhum ato publicou cálculo, para os testes do restante da consulta.</summary>
    internal static MontagemDoResultadoContestadoDaClassificacao SemCalculoPublicado(IProcessoSeletivoRepository processos) => new(
        Substitute.For<IPublicacoesDoCalculoRepository>(), Substitute.For<ILeitorDoCalculoDasInscricoes>(),
        new ConfiguracaoVigenteDoProcesso(processos, Substitute.For<IRegistroCodecsEnvelope>()),
        Substitute.For<IPareceresDaClassificacaoRepository>(), Substitute.For<IMotivoDeDecisaoDoProcessoRepository>(),
        Substitute.For<ICifradorDeTextoSensivel>(), Substitute.For<IDecisoesDaRequisicao>());

    private void PublicarOCalculo()
    {
        AtoDoProcesso ato = Banca.Publicar(Banca.Calculo.ItemDoEdital);
        AtoQueAbriuOPrazo = ato.Id;
        Publicacoes.ObterDoAtoAsync(ato.Id, Arg.Any<CancellationToken>())
            .Returns(PublicacaoDoCalculo.Registrar(ato, Banca.Calculo.Id, Banca.Calculo.OcorrenciaDoItem()));
    }
}
