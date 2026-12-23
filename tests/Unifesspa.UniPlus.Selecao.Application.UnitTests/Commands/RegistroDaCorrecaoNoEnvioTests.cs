namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FormularioDoEnvioDeTeste;

public sealed class RegistroDaCorrecaoNoEnvioTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RegistrarAsync_EnvioAceito_AplicaSomenteQuandoHaCorrecao(bool comCorrecao)
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        (await cenario.SubmeterAsync()).IsSuccess.Should().BeTrue();
        ICorrecaoPendenteRepository repositorio = CorrecoesPara(cenario.Inscricao, comCorrecao);
        IAplicacaoDaCorrecaoNoEnvio aplicacao = Substitute.For<IAplicacaoDaCorrecaoNoEnvio>();
        SubmissaoComAplicacaoDeTeste submissao = new(cenario.Inscricoes, cenario.Processos, cenario.Codecs, cenario.UnitOfWork, SubmeterDeTeste.UsuarioComCpf(cenario.Cpf))
        { Consultas = cenario.Consultas, Correcoes = repositorio, Aplicacao = aplicacao };
        Result<ReciboDaInscricaoDto> resultado = await submissao.SubmeterAsync(new SubmeterInscricaoCommand(ProcessoId, cenario.Pedido, PrecondicaoIfMatch.DeTags([cenario.Inscricao.ETag])));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await aplicacao.Received(comCorrecao ? 1 : 0).AplicarAsync(cenario.Inscricao.Id, Arg.Any<CorrecoesDaInscricao>(), Arg.Is<IReadOnlySet<Guid>>(ids => ids.Count == 0), Arg.Any<ConfiguracaoAvaliavel>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Todo envio registra o histórico dos documentos, depois de aplicar a correção e antes de acrescentar o comprovante")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RegistrarAsync_EnvioAceito_RegistraOHistoricoDosDocumentosNaOrdem(bool comCorrecao)
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        (await cenario.SubmeterAsync()).IsSuccess.Should().BeTrue();
        List<string> passos = [];
        SubmissaoComAplicacaoDeTeste submissao = new(cenario.Inscricoes, cenario.Processos, cenario.Codecs, cenario.UnitOfWork, SubmeterDeTeste.UsuarioComCpf(cenario.Cpf))
        { Consultas = cenario.Consultas, Correcoes = CorrecoesPara(cenario.Inscricao, comCorrecao), Aplicacao = Substitute.For<IAplicacaoDaCorrecaoNoEnvio>() };
        AnotarPassos(passos, submissao, cenario.Comprovantes);

        Result<ReciboDaInscricaoDto> resultado = await submissao.SubmeterAsync(new SubmeterInscricaoCommand(ProcessoId, cenario.Pedido, PrecondicaoIfMatch.DeTags([cenario.Inscricao.ETag])));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        passos.Should().Equal(comCorrecao ? ["correção", "histórico", "comprovante"] : ["histórico", "comprovante"]);
        await submissao.HistoricoDosDocumentos.Received(1).RegistrarAsync(
            new AutoriaDoEnvio(cenario.Inscricao.Id, "conta-1", resultado.Value!.Instante), Arg.Any<IReadOnlyList<DocumentoDoComprovante>>(), Arg.Any<CancellationToken>());
    }

    private static void AnotarPassos(List<string> passos, SubmissaoComAplicacaoDeTeste submissao, IComprovanteDaInscricaoRepository comprovantes)
    {
        submissao.Aplicacao.WhenForAnyArgs(static a => a.AplicarAsync(default, default!, default!, default!, default, default)).Do(_ => passos.Add("correção"));
        submissao.HistoricoDosDocumentos.WhenForAnyArgs(static h => h.RegistrarAsync(default!, default!, default)).Do(_ => passos.Add("histórico"));
        comprovantes.WhenForAnyArgs(static c => c.AdicionarComprovanteAsync(default!, default)).Do(_ => passos.Add("comprovante"));
    }

    private static ICorrecaoPendenteRepository CorrecoesPara(Inscricao inscricao, bool comCorrecao)
    {
        Dictionary<string, Guid> preenchimentos = inscricao.Formulario.FormulariosDasRespostas.FasesDosFormularios.Keys
            .ToDictionary(static codigo => codigo, static _ => Guid.NewGuid(), StringComparer.Ordinal);
        CorrecoesDaInscricao correcoes = new(inscricao.Id, preenchimentos, []);
        if (comCorrecao) correcoes.DoFormulario(preenchimentos.Keys.First(), inscricao.Formulario);
        ICorrecaoPendenteRepository repositorio = Substitute.For<ICorrecaoPendenteRepository>();
        repositorio.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(correcoes);
        return repositorio;
    }
}
