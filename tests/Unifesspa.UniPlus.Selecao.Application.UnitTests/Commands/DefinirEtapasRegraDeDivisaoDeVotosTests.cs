namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

/// <summary>
/// A regra de divisão de votos da etapa é opcional e entra na gravação integral: a omitida retira a declaração, o código
/// desconhecido é recusado com o campo da etapa e acumula com as demais recusas da mesma etapa e das outras.
/// </summary>
public sealed class DefinirEtapasRegraDeDivisaoDeVotosTests
{
    private const string Codigo = "RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA";
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FimAntesDoInicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static EtapaProcessoInput Etapa(int ordem, string? regra = null, Guid? id = null, string nome = "Heteroidentificação") => new(
        nome, CaraterEtapa.Classificatoria.Codigo(), TipoProvaObjetivaOrigemId, ordem, 1m, null, id,
        Produtos: [], Bancas: [], Recursos: [], RegraDeDivisaoDeVotos: regra, CondicaoDoPublico: PublicoAmplaConcorrencia());

    private static IProcessoSeletivoRepository RepositorioDe(ProcessoSeletivo processo)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return repository;
    }

    private static Task<Result> Gravar(ProcessoSeletivo processo, IUnitOfWork unitOfWork, params EtapaProcessoInput[] etapas) =>
        Executar(new DefinirEtapasCommand(processo.Id, etapas), RepositorioDe(processo), unitOfWork);

    private static (string? Campo, string Codigo)[] Recusas(Result resultado) =>
        [.. resultado.Errors.Select(static e => (e.Field, e.Error.Code))];

    [Fact(DisplayName = "A etapa com o código oficial grava a regra e a leitura a devolve com código e rótulo")]
    public async Task Handle_CodigoOficial_GravaEDevolve()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();

        Result resultado = await Gravar(processo, unitOfWork, Etapa(1, Codigo));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        EtapaProcessoDto dto = ApoioDaProjecaoDasBancas.ProjetarEtapa(processo.Etapas.Single());
        (dto.RegraDeDivisaoDeVotos!.Codigo, dto.RegraDeDivisaoDeVotos.Rotulo).Should().Be((Codigo, "Resultado favorável à pessoa candidata"));
        await unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O código que a leitura devolve, reenviado na gravação seguinte, mantém a mesma regra na mesma etapa")]
    public async Task Handle_IdaEVolta_MantemARegra()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        IProcessoSeletivoRepository repository = RepositorioDe(processo);
        (await Executar(new DefinirEtapasCommand(processo.Id, [Etapa(1, Codigo)]), repository, Substitute.For<IUnitOfWork>())).IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = processo.Etapas.Single();
        string devolvido = ApoioDaProjecaoDasBancas.ProjetarEtapa(etapa).RegraDeDivisaoDeVotos!.Codigo;

        Result resultado = await Executar(new DefinirEtapasCommand(processo.Id, [Etapa(1, devolvido, etapa.Id)]), repository, Substitute.For<IUnitOfWork>());

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.Should().ContainSingle().Which.Should().BeSameAs(etapa)
            .And.Match<EtapaProcesso>(e => e.RegraDeDivisaoDeVotos == RegraDeDivisaoDeVotos.ResultadoFavoravelAPessoaCandidata);
    }

    [Fact(DisplayName = "A etapa sem a regra grava sem regra, e a leitura devolve nulo")]
    public async Task Handle_Ausente_GravaSemRegra()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await Gravar(processo, Substitute.For<IUnitOfWork>(), Etapa(1));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        ApoioDaProjecaoDasBancas.ProjetarEtapa(processo.Etapas.Single()).RegraDeDivisaoDeVotos.Should().BeNull();
    }

    [Fact(DisplayName = "A gravação seguinte sem a regra retira a declaração da mesma etapa")]
    public async Task Handle_EtapaExistenteSemARegra_Retira()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        IProcessoSeletivoRepository repository = RepositorioDe(processo);
        (await Executar(new DefinirEtapasCommand(processo.Id, [Etapa(1, Codigo)]), repository, Substitute.For<IUnitOfWork>())).IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = processo.Etapas.Single();

        Result resultado = await Executar(new DefinirEtapasCommand(processo.Id, [Etapa(1, id: etapa.Id)]), repository, Substitute.For<IUnitOfWork>());

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.Should().ContainSingle().Which.Should().BeSameAs(etapa).And.Match<EtapaProcesso>(e => e.RegraDeDivisaoDeVotos == null);
    }

    [Fact(DisplayName = "O código desconhecido é recusado no campo da etapa, citando valor e etapa, e nada é gravado")]
    public async Task Handle_Desconhecido_RecusaENaoGrava()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();

        Result resultado = await Gravar(processo, unitOfWork, Etapa(1, "OUTRA_REGRA"));

        Recusas(resultado).Should().Equal(("etapas[0].regraDeDivisaoDeVotos", ProcessoSeletivoErrorCodes.RegraDeDivisaoDeVotosInvalida));
        resultado.Errors.Single().Error.Message.Should().Contain("\"OUTRA_REGRA\"").And.Contain("\"Heteroidentificação\"");
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A regra desconhecida acumula com a janela invertida e o tipo de decisão inválido da mesma etapa, na ordem da declaração")]
    public async Task Handle_DesconhecidaJanelaETipoInvalidos_RecusaAsTres()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        EtapaProcessoInput etapa = Etapa(1, "OUTRA_REGRA") with { Inicio = Inicio, Fim = FimAntesDoInicio, TiposDeDecisao = ["RECURSO_DA_BANCA"] };

        Result resultado = await Gravar(processo, Substitute.For<IUnitOfWork>(), etapa);

        Recusas(resultado).Should().Equal(
            ("etapas[0].fim", "EtapaProcesso.JanelaInvertida"),
            ("etapas[0].tiposDeDecisao[0]", MotivoDeDecisaoErrorCodes.TipoInvalido),
            ("etapas[0].regraDeDivisaoDeVotos", ProcessoSeletivoErrorCodes.RegraDeDivisaoDeVotosInvalida));
    }

    [Fact(DisplayName = "A regra desconhecida de uma etapa acumula com a de outra, por posição de etapa")]
    public async Task Handle_DesconhecidaEmDuasEtapas_RecusaPorPosicao()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await Gravar(
            processo, Substitute.For<IUnitOfWork>(), Etapa(1, "UMA"), Etapa(2, Codigo, nome: "Redação"), Etapa(3, "OUTRA", nome: "Entrevista"));

        Recusas(resultado).Should().Equal(
            ("etapas[0].regraDeDivisaoDeVotos", ProcessoSeletivoErrorCodes.RegraDeDivisaoDeVotosInvalida),
            ("etapas[2].regraDeDivisaoDeVotos", ProcessoSeletivoErrorCodes.RegraDeDivisaoDeVotosInvalida));
    }
}
