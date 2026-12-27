namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Quem abre o que a pessoa escreveu e enviou no recurso, e em que ordem a consulta recusa: permissão e designação, julgamento
/// da banca, impedimento, fim do prazo e, onde uma só pessoa decide, com quem está o recurso. Nada é lido antes do registro.
/// </summary>
public sealed class LeituraDoRecursoPelaBancaTests
{
    private const string SemPermissao = "ProcessoSeletivo.NaoEncontrado";

    private static readonly PessoaDaBanca DeFora = new("emissor", "de-fora");
    private static readonly DateTimeOffset AntesDoFim = CenarioDaBancaQueJulga.FimDoPrazo.AddTicks(-1);

    private readonly CenarioDoResultadoContestado _contestado = new();
    private readonly IRecursosApresentados _recursos = Substitute.For<IRecursosApresentados>();
    private readonly IDocumentosDoRecurso _documentos = Substitute.For<IDocumentosDoRecurso>();
    private readonly IComprovanteDaInscricaoRepository _comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
    private readonly IPublicacoesDoCalculoRepository _publicacoes = Substitute.For<IPublicacoesDoCalculoRepository>();
    private readonly ILeitorDoCalculoDasInscricoes _calculos = Substitute.For<ILeitorDoCalculoDasInscricoes>();
    private readonly ICifradorDeTextoSensivel _cifradorDeTexto = Substitute.For<ICifradorDeTextoSensivel>();

    [Fact(DisplayName = "Na banca que vota, toda pessoa designada abre o recurso, e a inscrição fica registrada")]
    public async Task Votacao_PessoaDesignada_Abre()
    {
        CenarioDaBancaQueJulga cenario = new();
        cenario.Atua(cenario.Integrante);
        cenario.Negar(PermissaoSelecao.RecursosPresidirJulgamento);

        (await cenario.AbrirRecursoAsync()).ValorEsperado().Julgamento.Id.Should().Be(cenario.Julgamento.Id);

        await RegistrosDaInscricao(cenario, 1);
    }

    [Fact(DisplayName = "Onde uma só pessoa decide, o recurso livre não abre para quem não conduz e abre depois de assumido")]
    public async Task UmaSoPessoa_QuemNaoConduz_PrecisaEstarComORecurso()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        cenario.Atua(cenario.Integrante);
        cenario.Negar(PermissaoSelecao.RecursosPresidirJulgamento);

        (await RecusaAsync(cenario)).Should().Be(JulgamentoDeRecursoErrorCodes.NaoEstaComVoce);
        await RegistrosDaInscricao(cenario, 0);
        cenario.Entregar(cenario.Integrante);

        (await cenario.AbrirRecursoAsync()).IsSuccess.Should().BeTrue();
        await RegistrosDaInscricao(cenario, 1);
    }

    [Fact(DisplayName = "Onde uma só pessoa decide, quem conduz a banca abre o recurso que está com outra pessoa")]
    public async Task UmaSoPessoa_QuemConduz_Abre()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        cenario.Entregar(cenario.Integrante);
        cenario.Atua(cenario.Presidencia);

        (await cenario.AbrirRecursoAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "As recusas saem na ordem: impedimento, fim do prazo, com quem está o recurso; e só então há registro")]
    public async Task Recusas_NaOrdem()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada(umaSoPessoa: true);
        cenario.Avaliaram(cenario.Vice.Pessoa);
        cenario.Atua(cenario.Integrante);
        cenario.Negar(PermissaoSelecao.RecursosPresidirJulgamento);
        (await RecusaAsync(cenario, AntesDoFim)).Should().Be(SemPermissao);
        cenario.Avaliaram(DeFora);
        (await RecusaAsync(cenario, AntesDoFim)).Should().Be(JulgamentoDeRecursoErrorCodes.PrazoEmCurso);
        (await RecusaAsync(cenario, CenarioDaBancaQueJulga.FimDoPrazo)).Should().Be(JulgamentoDeRecursoErrorCodes.NaoEstaComVoce);
        await RegistrosDaInscricao(cenario, 0);
    }

    [Fact(DisplayName = "Sem saber quem avaliou, onde isso decide quem julga, o recurso não abre, antes mesmo de conferir o prazo")]
    public async Task SemSaberQuemAvaliou_Recusa()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        (await RecusaAsync(cenario, AntesDoFim)).Should().Be(JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada);

        await RegistrosDaInscricao(cenario, 0);
    }

    [Fact(DisplayName = "Sem a permissão de julgar, a resposta é a de quem não encontra, e o julgamento nem é lido")]
    public async Task SemPermissao_NadaEhLido()
    {
        CenarioDaBancaQueJulga cenario = new();
        cenario.Negar(PermissaoSelecao.RecursosJulgar);

        (await RecusaAsync(cenario)).Should().Be(SemPermissao);

        cenario.Julgamentos.ReceivedCalls().Should().BeEmpty();
        await RegistrosDaInscricao(cenario, 0);
    }

    [Fact(DisplayName = "O julgamento que não é desta banca não é encontrado e não é registrado")]
    public async Task DeOutraBanca_NaoEncontrado()
    {
        CenarioDaBancaQueJulga cenario = new();

        (await cenario.AbrirRecursoAsync(Guid.CreateVersion7())).Error!.Code.Should().Be(JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado);

        await RegistrosDaInscricao(cenario, 0);
    }

    [Fact(DisplayName = "O julgamento já decidido segue o mesmo caminho e registra a inscrição")]
    public async Task Decidido_Registra()
    {
        CenarioDaBancaQueJulga cenario = new();
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        cenario.Escolher(motivo);
        await cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        (await cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).IsSuccess.Should().BeTrue();

        (await cenario.AbrirRecursoAsync()).IsSuccess.Should().BeTrue();

        await RegistrosDaInscricao(cenario, 1);
    }

    [Fact(DisplayName = "A consulta recusada não lê o recurso, os documentos nem o comprovante")]
    public async Task Consulta_Recusada_NadaEhLido()
    {
        CenarioDaBancaQueJulga cenario = new();

        (await ConsultarAsync(cenario, AntesDoFim)).Error!.Code.Should().Be(JulgamentoDeRecursoErrorCodes.PrazoEmCurso);

        NadaFoiLido();
    }

    [Fact(DisplayName = "Sem conseguir registrar o acesso, a consulta falha sem ler nem decifrar o recurso")]
    public async Task Consulta_RegistroFalha_NadaEhLido()
    {
        CenarioDaBancaQueJulga cenario = new();
        cenario.Acesso.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("falha de teste")));

        Func<Task> consultar = () => ConsultarAsync(cenario);

        await consultar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        NadaFoiLido();
    }

    private static async Task<string> RecusaAsync(CenarioDaBancaQueJulga cenario, DateTimeOffset? instante = null) =>
        (await cenario.AbrirRecursoAsync(instante: instante)).Error!.Code;

    private static Task RegistrosDaInscricao(CenarioDaBancaQueJulga cenario, int vezes) => cenario.Acesso.Received(vezes).RegistrarParaCadaAsync(
        Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
        Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == cenario.Julgamento.InscricaoId), resourceEhInscricao: true,
        Arg.Any<CancellationToken>());

    private void NadaFoiLido()
    {
        _recursos.ReceivedCalls().Should().BeEmpty();
        _documentos.ReceivedCalls().Should().BeEmpty();
        _comprovantes.ReceivedCalls().Should().BeEmpty();
        _publicacoes.ReceivedCalls().Should().BeEmpty();
        _calculos.ReceivedCalls().Should().BeEmpty();
        _cifradorDeTexto.ReceivedCalls().Should().BeEmpty();
        _contestado.Resultados.ReceivedCalls().Should().BeEmpty();
        _contestado.Cifrador.ReceivedCalls().Should().BeEmpty();
    }

    private Task<Result<ConteudoDoRecursoParaABancaDto>> ConsultarAsync(CenarioDaBancaQueJulga cenario, DateTimeOffset? instante = null)
    {
        CenarioDoRecurso recurso = new();
        MontagemDoResultadoContestadoDaClassificacao daClassificacao = new(
            _publicacoes, _calculos, new(recurso.Processos, Substitute.For<IRegistroCodecsEnvelope>()),
            Substitute.For<IPareceresDaClassificacaoRepository>(), Substitute.For<IMotivoDeDecisaoDoProcessoRepository>(),
            _cifradorDeTexto, Substitute.For<IDecisoesDaRequisicao>());
        MontagemDoConteudoDoRecursoDaBanca montagem = new(
            ConteudoDoRecursoDaBancaTests.Reexames(new(_recursos, recurso.Resultados, _documentos)),
            recurso.DocumentosAReenviar,
            new PessoasDosDocumentosDoRecurso(_comprovantes, recurso.DocumentosAReenviar, recurso.Integrantes()), _contestado.Montagem, daClassificacao);

        return ObterConteudoDoRecursoDaBancaQueryHandler.Handle(
            new(cenario.Julgamento.ProcessoSeletivoId, cenario.Ato, cenario.Julgamento.Id), cenario.AcessoAoJulgamento, montagem,
            instante is { } agora ? new FakeTimeProvider(agora) : cenario.Relogio, CancellationToken.None);
    }
}
