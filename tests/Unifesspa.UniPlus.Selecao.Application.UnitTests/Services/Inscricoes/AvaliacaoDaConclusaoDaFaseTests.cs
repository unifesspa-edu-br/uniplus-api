namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Inscricoes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AvaliacaoDaConclusaoDaFaseTests
{
    private static readonly Guid ProcessoId = Guid.NewGuid();
    private static readonly Guid InscricaoId = Guid.NewGuid();
    private static readonly Guid Versao = Guid.NewGuid();
    private static readonly ChaveLocal Fase = ChaveLocal.Criar("inscricao").Value;
    private static readonly CodigoDoFormulario Primeiro = CodigoDoFormulario.Criar("PRIMEIRO").Value!;
    private static readonly CodigoDoFormulario Segundo = CodigoDoFormulario.Criar("SEGUNDO").Value!;
    private readonly IConclusoesDeFase _conclusoes = Substitute.For<IConclusoesDeFase>();
    private readonly IEnviosDeFormulario _envios = Substitute.For<IEnviosDeFormulario>();

    [Fact]
    public async Task AvaliarAsync_UmObrigatorioFaltante_RetornaPendenteComCodigoFaltante()
    {
        PrepararEnvios(Envio("PRIMEIRO", "inscricao"));
        ResultadoDaAvaliacaoDaConclusao resultado = await Avaliar([Primeiro, Segundo]);
        resultado.Should().BeOfType<ResultadoDaAvaliacaoDaConclusao.Pendente>()
            .Which.CodigosQueFaltam.Should().Equal(Segundo);
    }

    [Fact]
    public async Task AvaliarAsync_ObrigatorioAcrescentado_PreservaConclusaoHistorica()
    {
        Guid anterior = Guid.NewGuid();
        DateTimeOffset instante = DateTimeOffset.UnixEpoch.AddDays(1);
        PrepararEnvios(new EnvioDeFormulario("PRIMEIRO", "inscricao", anterior, instante));
        Dictionary<Guid, IReadOnlyList<CodigoDoFormulario>> obrigatorios = new Dictionary<Guid, IReadOnlyList<CodigoDoFormulario>>
        {
            [anterior] = [Primeiro],
            [Versao] = [Primeiro, Segundo],
        };
        ResultadoDaAvaliacaoDaConclusao resultado = await new AvaliacaoDaConclusaoDaFase(_conclusoes, _envios)
            .AvaliarAsync(ProcessoId, InscricaoId, Fase, Versao, obrigatorios, CancellationToken.None);
        ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro cumprida = resultado.Should().BeOfType<ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro>().Which;
        cumprida.VersaoConfiguracaoId.Should().Be(anterior);
        cumprida.ConcluidaEm.Should().Be(instante);
    }

    [Fact]
    public async Task AvaliarAsync_VersaoVigenteExigeSoOQueJaFoiEnviado_RetornaCumpridaNaVersaoVigente()
    {
        Guid anterior = Guid.NewGuid();
        DateTimeOffset primeiro = DateTimeOffset.UnixEpoch.AddDays(1);
        DateTimeOffset segundo = DateTimeOffset.UnixEpoch.AddDays(2);
        PrepararEnvios(new EnvioDeFormulario("PRIMEIRO", "inscricao", anterior, primeiro), new EnvioDeFormulario("SEGUNDO", "inscricao", anterior, segundo));
        Dictionary<Guid, IReadOnlyList<CodigoDoFormulario>> obrigatorios = new Dictionary<Guid, IReadOnlyList<CodigoDoFormulario>>
        {
            [anterior] = [Primeiro, Segundo, CodigoDoFormulario.Criar("TERCEIRO").Value!],
            [Versao] = [Primeiro, Segundo],
        };
        ResultadoDaAvaliacaoDaConclusao resultado = await new AvaliacaoDaConclusaoDaFase(_conclusoes, _envios)
            .AvaliarAsync(ProcessoId, InscricaoId, Fase, Versao, obrigatorios, CancellationToken.None);
        ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro cumprida = resultado.Should().BeOfType<ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro>().Which;
        cumprida.VersaoConfiguracaoId.Should().Be(Versao);
        cumprida.ConcluidaEm.Should().Be(segundo);
    }

    [Fact]
    public async Task AvaliarAsync_ConclusaoGravadaEObrigatorioNovo_PreservaConclusao()
    {
        ConclusaoDeFase conclusao = new(Guid.NewGuid(), DateTimeOffset.UnixEpoch, OrigemDaConclusaoDeFase.Envio);
        _conclusoes.ObterAsync(InscricaoId, Fase, Arg.Any<CancellationToken>()).Returns(conclusao);
        ResultadoDaAvaliacaoDaConclusao resultado = await Avaliar([Primeiro, Segundo]);
        resultado.Should().BeOfType<ResultadoDaAvaliacaoDaConclusao.Concluida>().Which.Conclusao.Should().Be(conclusao);
        await _envios.DidNotReceiveWithAnyArgs().PorInscricaoAsync(default, default, default);
    }

    [Fact]
    public async Task AvaliarAsync_SemObrigatorios_NaoSeAplicaNemGrava()
    {
        ResultadoDaAvaliacaoDaConclusao resultado = await Avaliar([]);
        resultado.Should().BeOfType<ResultadoDaAvaliacaoDaConclusao.NaoAplicavel>();
        await _conclusoes.DidNotReceiveWithAnyArgs().AdicionarSeAusenteAsync(default, default, default!, default);
    }

    [Fact]
    public async Task AvaliarAsync_TodosEnviadosSemConclusao_RetornaCumpridaSemRegistro()
    {
        PrepararEnvios(Envio("PRIMEIRO", "inscricao"), Envio("SEGUNDO", "inscricao"));
        ResultadoDaAvaliacaoDaConclusao resultado = await Avaliar([Primeiro, Segundo]);
        resultado.Should().BeOfType<ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro>();
        await _conclusoes.DidNotReceiveWithAnyArgs().AdicionarSeAusenteAsync(default, default, default!, default);
    }

    [Fact]
    public async Task AvaliarAsync_MesmoCodigoEmOutraFase_RetornaPendente()
    {
        PrepararEnvios(Envio("PRIMEIRO", "outra"));
        ResultadoDaAvaliacaoDaConclusao resultado = await Avaliar([Primeiro]);
        resultado.Should().BeOfType<ResultadoDaAvaliacaoDaConclusao.Pendente>().Which.CodigosQueFaltam.Should().Equal(Primeiro);
    }

    [Fact]
    public async Task AvaliarAsync_EnvioForaDaLista_NaoInterfere()
    {
        PrepararEnvios(Envio("PRIMEIRO", "inscricao"), Envio("OUTRO", "inscricao"));
        ResultadoDaAvaliacaoDaConclusao resultado = await Avaliar([Primeiro, Segundo]);
        resultado.Should().BeOfType<ResultadoDaAvaliacaoDaConclusao.Pendente>().Which.CodigosQueFaltam.Should().Equal(Segundo);
    }

    [Fact]
    public async Task AvaliarAsync_FalhaNaLeituraDosEnvios_PropagaExcecao()
    {
        InvalidOperationException falha = new("Falha na leitura dos envios.");
        _envios.PorInscricaoAsync(ProcessoId, InscricaoId, Arg.Any<CancellationToken>()).Returns(Task.FromException<IReadOnlyList<EnvioDeFormulario>>(falha));
        Func<Task> acao = async () => await Avaliar([Primeiro]);
        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(falha);
    }

    [Fact]
    public async Task AvaliarAsync_FalhaNaLeituraDaConclusao_PropagaExcecao()
    {
        InvalidOperationException falha = new("Falha na leitura da conclusão.");
        _conclusoes.ObterAsync(InscricaoId, Fase, Arg.Any<CancellationToken>()).Returns(Task.FromException<ConclusaoDeFase?>(falha));
        Func<Task> acao = async () => await Avaliar([]);
        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(falha);
    }

    [Fact]
    public void Pendente_ListaVazia_RecusaConstrucao()
    {
        Action acao = () => _ = new ResultadoDaAvaliacaoDaConclusao.Pendente([]);
        acao.Should().Throw<ArgumentException>();
    }

    private Task<ResultadoDaAvaliacaoDaConclusao> Avaliar(IReadOnlyList<CodigoDoFormulario> obrigatorios) =>
        new AvaliacaoDaConclusaoDaFase(_conclusoes, _envios).AvaliarAsync(ProcessoId, InscricaoId, Fase, Versao, new Dictionary<Guid, IReadOnlyList<CodigoDoFormulario>> { [Versao] = obrigatorios }, CancellationToken.None);

    private void PrepararEnvios(params EnvioDeFormulario[] envios) =>
        _envios.PorInscricaoAsync(ProcessoId, InscricaoId, Arg.Any<CancellationToken>()).Returns(envios);

    private static EnvioDeFormulario Envio(string codigo, string fase) => new(codigo, fase, Versao, DateTimeOffset.UnixEpoch);
}
