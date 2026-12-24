namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A versão vigente destes testes não declara a precisão da nota: ela só pode vir da versão que o cálculo leu.</summary>
public sealed class ClassificacaoDefinitivaDoProcessoTests
{
    private const string DadoDoFada = "SOLICITA_FATOR_ATENUACAO";
    private static readonly DateTimeOffset CalculadoEm = CenarioDosProdutosPrevistos.Agora.AddDays(-2);
    private static readonly Guid Curso = Guid.CreateVersion7();
    private static readonly Guid CursoVazio = Guid.CreateVersion7();
    private static readonly Guid Primeira = Guid.CreateVersion7();
    private static readonly Guid Segunda = Guid.CreateVersion7();

    private readonly CenarioDoDefinitivoDaClassificacao _cenario = new();
    private readonly ILeitorDasVagasDoCalculo _calculos = Substitute.For<ILeitorDasVagasDoCalculo>();
    private readonly IComprovanteDaInscricaoRepository _comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();

    [Fact(DisplayName = "Sem definitivo publicado, responde que não há de onde convocar")]
    public async Task Ler_NaoPublicado_SemDefinitivo() =>
        (await LerAsync()).Should().Be(new DefinitivoPublicado(SituacaoDoDefinitivo.SemDefinitivo, Classificacao: null));

    [Fact(DisplayName = "O definitivo publicado sem cálculo responde essa situação, sem procurar cálculo")]
    public async Task Ler_SemLigacao_SemCalculo()
    {
        _cenario.Edital.Publicar(CenarioDosProdutosPrevistos.Materia, _cenario.Definitivo.Id);

        (await LerAsync()).Should().Be(new DefinitivoPublicado(SituacaoDoDefinitivo.SemCalculo, Classificacao: null));
        _calculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O definitivo com cálculo traz o ato, os classificados e as vagas, inclusive as do curso sem classificado")]
    public async Task Ler_ComCalculo_TrazOQueOCalculoDecidiu()
    {
        ResultadoPublicadoDoItem.ComCalculo publicado = PublicarCalculo(VersaoDoCalculo(comFada: true));

        DefinitivoPublicado definitivo = await LerAsync();

        definitivo.Situacao.Should().Be(SituacaoDoDefinitivo.ComCalculo);
        definitivo.Classificacao!.AtoId.Should().Be(publicado.AtoId);
        definitivo.Classificacao.ClassificadosNasVagas.Should().Equal(
            new ClassificadoParaAVaga(Primeira, Curso, "AC", "AC", 1, new DesempenhoDoClassificado(1, "805.00", AcrescimoAplicado: true)),
            new ClassificadoParaAVaga(Segunda, Curso, "LB_Q", "LI_EP", 2, new DesempenhoDoClassificado(4, "750.12", AcrescimoAplicado: false)));
        definitivo.Classificacao.Vagas.Should().Equal(new VagasDoCurso(Curso, 3, 1), new VagasDoCurso(CursoVazio, 2, 2));
    }

    [Fact(DisplayName = "Quando a versão que o cálculo leu não oferece o acréscimo, ele sai sem valor, e não como não aplicado")]
    public async Task Ler_VersaoSemFada_AcrescimoNulo()
    {
        PublicarCalculo(VersaoDoCalculo(comFada: false));

        (await LerAsync()).Classificacao!.ClassificadosNasVagas.Should().OnlyContain(static c => c.Desempenho.AcrescimoAplicado == null);
    }

    [Fact(DisplayName = "A versão do cálculo que não declara a precisão da nota interrompe a leitura")]
    public async Task Ler_VersaoSemPrecisao_Interrompe()
    {
        PublicarCalculo(_cenario.VersaoCom(ApoioDaListaDeInscricoes.EnvelopeComOfertas()));

        await InterrompeAsync(LerAsync, "*precisão da nota final*");
    }

    [Fact(DisplayName = "A versão do cálculo que não se lê interrompe a leitura")]
    public async Task Ler_VersaoDoCalculoAusente_Interrompe()
    {
        PublicarCalculo(Guid.CreateVersion7());

        await InterrompeAsync(LerAsync, "*A versão do edital que o cálculo*não pôde ser lida*");
    }

    [Theory(DisplayName = "O cálculo que o processo não tem, ou que parou por empate, interrompe a leitura")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ler_CalculoInvalido_Interrompe(bool interrompido)
    {
        ResultadoPublicadoDoItem.ComCalculo publicado = PublicarCalculo(VersaoDoCalculo(comFada: true));
        _calculos.LerAsync(_cenario.ProcessoId, publicado.CalculoId, Arg.Any<CancellationToken>())
            .Returns(interrompido ? Calculo(Guid.CreateVersion7()) with { Situacao = SituacaoDoCalculo.InterrompidoPorEmpate } : null);

        await InterrompeAsync(LerAsync, "*não é um cálculo concluído*");
    }

    [Fact(DisplayName = "As modalidades de cada pessoa vêm do cálculo que o definitivo publicou")]
    public async Task ModalidadesConcorridas_ComCalculo_DoCalculo()
    {
        ResultadoPublicadoDoItem.ComCalculo publicado = PublicarCalculo(Guid.CreateVersion7());
        Dictionary<Guid, IReadOnlyList<string>> modalidades = new() { [Primeira] = ["AC", "LB_Q"] };
        _calculos.ModalidadesAsync(publicado.CalculoId, Curso, Arg.Is<IReadOnlyCollection<Guid>>(static ids => ids.SequenceEqual(new[] { Primeira })), Arg.Any<CancellationToken>())
            .Returns(modalidades);

        (await Definitiva().ModalidadesConcorridasAsync(_cenario.ProcessoId, Curso, [Primeira])).Should().BeSameAs(modalidades);
    }

    [Fact(DisplayName = "O pedido do FADA é o do instante do cálculo, e só das inscrições que participaram dele")]
    public async Task SolicitacoesDoFada_ComCalculo_NoInstanteDoCalculo()
    {
        ResultadoPublicadoDoItem.ComCalculo publicado = PublicarCalculo(Guid.CreateVersion7());
        Guid[] consultadas = [Primeira, Guid.CreateVersion7()];
        _calculos.InscricoesDoCalculoAsync(publicado.CalculoId, consultadas, Arg.Any<CancellationToken>()).Returns([Primeira]);
        Dictionary<Guid, bool> pedidos = new() { [Primeira] = true };
        _comprovantes.ObterRespostasSimNoInstanteAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(static ids => ids.SequenceEqual(new[] { Primeira })), DadoDoFada, CalculadoEm, Arg.Any<CancellationToken>()).Returns(pedidos);

        (await Definitiva().SolicitacoesDoFadaAsync(_cenario.ProcessoId, DadoDoFada, consultadas)).Should().BeSameAs(pedidos);
    }

    [Fact(DisplayName = "O dado de cifra individual não é lido pelo comprovante, e a consulta se interrompe")]
    public async Task SolicitacoesDoFada_DadoDeCifraIndividual_Interrompe()
    {
        PublicarCalculo(Guid.CreateVersion7());

        await InterrompeAsync(() => Definitiva().SolicitacoesDoFadaAsync(_cenario.ProcessoId, "IDENTIDADE_GENERO", [Primeira]), "*cifra individual*");
        _comprovantes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem cálculo publicado, as consultas por pessoa se interrompem, em vez de responder que ninguém consta")]
    public async Task PorPessoa_SemCalculo_Interrompe()
    {
        await InterrompeAsync(() => Definitiva().ModalidadesConcorridasAsync(_cenario.ProcessoId, Curso, [Primeira]), "*não tem resultado definitivo*");
        await InterrompeAsync(() => Definitiva().SolicitacoesDoFadaAsync(_cenario.ProcessoId, DadoDoFada, [Primeira]), "*não tem resultado definitivo*");
    }

    [Fact(DisplayName = "O classificado lido do cálculo não mostra a modalidade nem a nota em texto")]
    public void ClassificadoNoCalculo_EmTexto_SoAInscricao() =>
        Calculo(Guid.CreateVersion7()).Classificados[0].ToString().Should().Be($"ClassificadoNoCalculo {Primeira}");

    private static async Task InterrompeAsync<T>(Func<Task<T>> leitura, string mensagem) =>
        (await FluentActions.Awaiting(leitura).Should().ThrowAsync<InvalidOperationException>()).WithMessage(mensagem);

    private Task<DefinitivoPublicado> LerAsync() => Definitiva().LerAsync(_cenario.ProcessoId);

    private ClassificacaoDefinitivaDoProcesso Definitiva() => new(_cenario.Leitura, _calculos, _cenario.Configuracoes, _comprovantes);

    private ResultadoPublicadoDoItem.ComCalculo PublicarCalculo(Guid versaoId)
    {
        ResultadoPublicadoDoItem.ComCalculo publicado = _cenario.PublicarComCalculo(_cenario.Definitivo.Id);
        _calculos.LerAsync(_cenario.ProcessoId, publicado.CalculoId, Arg.Any<CancellationToken>()).Returns(Calculo(versaoId));
        return publicado;
    }

    private static VagasDoCalculo Calculo(Guid versaoId) => new(versaoId, SituacaoDoCalculo.Concluido, CalculadoEm,
        [new(Primeira, Curso, "AC", "AC", 1, 1, 805m, true), new(Segunda, Curso, "LB_Q", "LI_EP", 2, 4, 750.12m, false)],
        [new(Curso, 3, 1), new(CursoVazio, 2, 2)]);

    private Guid VersaoDoCalculo(bool comFada)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2027 — Versão do cálculo");
        processo.DefinirClassificacao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem()).IsSuccess.Should().BeTrue();
        if (comFada) processo.DefinirFada(true, Fada()).IsSuccess.Should().BeTrue();
        return _cenario.VersaoCom(ApoioDaListaDeInscricoes.EnvelopeDoProcesso(processo));
    }

    private static ConfiguracaoDoFada Fada() => ConfiguracaoDoFada.Criar(
        ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", new string('a', 64)), 1.20m, null, DadoDoFada,
        new BaseLegalCongelada(Guid.CreateVersion7(), "PORTARIA_UNIFESSPA_NO_2514_2023", "PORTARIA", "Portaria de teste", "Descrição de teste",
            [("1504208", "Marabá", "PA")])).Value!;
}
