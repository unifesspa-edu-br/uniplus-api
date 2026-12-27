namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PublicacaoDoAtoDoDefinitivoTests
{
    [Fact(DisplayName = "O definitivo grava cada julgamento com o ato e a chamada")]
    public async Task Registrar_ComJulgamentos_GravaCadaJulgamento()
    {
        CenarioDaPublicacaoDoAtoAvulso cenario = new();
        Guid inscricao = Guid.NewGuid();
        Guid primeiro = Guid.NewGuid();
        Guid segundo = Guid.NewGuid();
        AtoAPublicar ato = await CriarAtoAsync(cenario, [new(inscricao, primeiro), new(inscricao, segundo)]);
        Result<AtoDoProcesso> resultado = await Servico(cenario).RegistrarSemGravarAsync(ato, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        cenario.JulgamentosDoDefinitivo.Received(1).AdicionarVarios(Arg.Is<IReadOnlyCollection<JulgamentoDoDefinitivo>>(itens =>
            itens.Count == 2 && itens.All(item => item.AtoId == resultado.Value!.Id && item.ProcessoSeletivoId == cenario.ProcessoId
                && item.ChamadaId == ato.PublicacaoDoItem!.Contexto!.ChamadaId && item.InscricaoId == inscricao)
            && itens.Any(item => item.JulgamentoId == primeiro) && itens.Any(item => item.JulgamentoId == segundo)));
    }

    [Fact(DisplayName = "O definitivo sem contexto grava o julgamento sem chamada")]
    public async Task Registrar_SemContexto_GravaJulgamentoSemChamada()
    {
        CenarioDaPublicacaoDoAtoAvulso cenario = new();
        Guid inscricao = Guid.NewGuid(), julgamento = Guid.NewGuid();
        AtoAPublicar ato = await CriarAtoAsync(cenario, [new(inscricao, julgamento)], semContexto: true);
        Result<AtoDoProcesso> resultado = await Servico(cenario).RegistrarSemGravarAsync(ato, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        cenario.JulgamentosDoDefinitivo.Received(1).AdicionarVarios(Arg.Is<IReadOnlyCollection<JulgamentoDoDefinitivo>>(itens =>
            itens.Count == 1 && itens.All(item => item.AtoId == resultado.Value!.Id && item.ChamadaId == null
                && item.InscricaoId == inscricao && item.JulgamentoId == julgamento)));
    }

    [Fact(DisplayName = "Sem julgamentos o definitivo não grava registros de julgamento")]
    public async Task Registrar_SemJulgamentos_NaoGravaJulgamentos()
    {
        CenarioDaPublicacaoDoAtoAvulso cenario = new();
        AtoAPublicar ato = await CriarAtoAsync(cenario, []);
        (await Servico(cenario).RegistrarSemGravarAsync(ato, CancellationToken.None)).IsSuccess.Should().BeTrue();
        cenario.JulgamentosDoDefinitivo.DidNotReceiveWithAnyArgs().AdicionarVarios(default!);
    }

    [Fact(DisplayName = "O registro do definitivo inclui os atos preliminares informados")]
    public async Task RegistrarSemGravar_Definitivo_RepassaAtosPreliminares()
    {
        CenarioDaPublicacaoDoAtoAvulso cenario = new();
        CertameDivulgado divulgado = (await cenario.Divulgados.ObterParaMutacaoAsync(cenario.ProcessoId, CancellationToken.None))!;
        Guid preliminar = Guid.NewGuid();
        AtoAPublicar ato = new(cenario.Comando(), CenarioDaPublicacaoDoAtoAvulso.DataDoAto, "Direção",
            new("CEPS", divulgado), new("AVISO", "Aviso", false, false, false, false, PublicavelComoAvulso: true),
            new(cenario.Principal, []), CenarioDaPublicacaoDoAtoAvulso.Agora, PublicacaoDefinitiva())
        { PreliminaresDoDefinitivo = [preliminar] };
        PublicacaoDoAtoDoProcesso servico = new(cenario.Atos, cenario.Prazos, cenario.PublicacoesDoCalculo, cenario.Resultados,
            cenario.JulgamentosDoDefinitivo, cenario.Registro, cenario.UnitOfWork);

        Result<AtoDoProcesso> resultado = await servico.RegistrarSemGravarAsync(ato, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.PreliminaresDoDefinitivo.Should().ContainSingle().Which.AtoPreliminarId.Should().Be(preliminar);
    }

    private static PublicacaoDoItemDoEdital PublicacaoDefinitiva(bool semContexto = false)
    {
        FaseCronograma fase = CenarioDoResultadoDaChamada.FaseDeHabilitacaoComDefinitivo();
        ProdutoDaFase produto = fase.Produtos.Single(item => item.Papel == PapelDaPublicacaoPrevista.Definitivo);
        return PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaFase(fase, produto), 1,
            contexto: semContexto ? null : new(Guid.NewGuid(), Guid.NewGuid()));
    }

    private static async Task<AtoAPublicar> CriarAtoAsync(CenarioDaPublicacaoDoAtoAvulso cenario, IReadOnlyList<JulgamentoComposto> julgamentos, bool semContexto = false)
    {
        CertameDivulgado divulgado = (await cenario.Divulgados.ObterParaMutacaoAsync(cenario.ProcessoId, CancellationToken.None))!;
        return new(cenario.Comando(), CenarioDaPublicacaoDoAtoAvulso.DataDoAto, "Direção", new("CEPS", divulgado),
            new("AVISO", "Aviso", false, false, false, false, PublicavelComoAvulso: true), new(cenario.Principal, []),
            CenarioDaPublicacaoDoAtoAvulso.Agora, PublicacaoDefinitiva(semContexto))
        { JulgamentosCompostos = julgamentos };
    }

    private static PublicacaoDoAtoDoProcesso Servico(CenarioDaPublicacaoDoAtoAvulso cenario) => new(
        cenario.Atos, cenario.Prazos, cenario.PublicacoesDoCalculo, cenario.Resultados, cenario.JulgamentosDoDefinitivo, cenario.Registro, cenario.UnitOfWork);
}
