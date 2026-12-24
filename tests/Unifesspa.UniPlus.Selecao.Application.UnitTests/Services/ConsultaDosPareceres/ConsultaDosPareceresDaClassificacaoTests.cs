namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConsultaDosPareceresDaClassificacaoTests
{
    private const int Eliminada = CenarioDoParecerDaClassificacao.Eliminada;
    private const int PorOutraCausa = CenarioDoParecerDaClassificacao.EliminadaPorOutraCausa;

    [Fact(DisplayName = "A lista traz as pessoas do cálculo na ordem do número, com os cursos e sem parecer")]
    public async Task ListarAsync_SemFiltro_TodasNaOrdemDoNumero()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();

        PaginaDaConsulta<InscricaoComParecerDto> pagina = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!;

        pagina.Itens.Select(static item => item.InscricaoId).Should().Equal(c.Parecer.NoCalculo.Reverse());
        pagina.Itens[0].NumeroInscricao.Should().Be(c.Numero(PorOutraCausa));
        pagina.Itens.Should().OnlyContain(static item => item.Parecer == null && item.Cursos.Count == 1);
        pagina.Itens[^1].Cursos.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Opcao = 1, Nome = "Medicina", Eliminada = false });
        pagina.Total.Should().Be(9);
    }

    [Fact(DisplayName = "Quem foi eliminado aparece com as causas por extenso, a falta primeiro, e o grupo delas; quem não foi, sem causa")]
    public async Task ListarAsync_Eliminadas_CausasComOsLimites()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();

        IReadOnlyList<InscricaoComParecerDto> itens = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens;

        InscricaoComParecerDto eliminada = De(c, itens, Eliminada), outra = De(c, itens, PorOutraCausa), favoravel = De(c, itens, 0);
        eliminada.Causas.Select(static causa => causa.Codigo).Should().Equal(
            "ELIMINACAO_FALTA_EM_DIA_DE_PROVA_ENEM", "ELIMINACAO_CORTE_EM_AREA", "SEM_RESULTADO");
        outra.Causas.Should().ContainSingle().Which.Descricao.Should().StartWith("Nota abaixo de 400 em ");
        outra.GrupoDeCausas.Should().NotBe(eliminada.GrupoDeCausas);
        eliminada.Cursos.Should().OnlyContain(static curso => curso.Eliminada);
        (favoravel.GrupoDeCausas, favoravel.Causas.Count).Should().Be((null, 0));
    }

    [Fact(DisplayName = "O parecer dado no cálculo vale; o de um cálculo anterior deixou de valer e diz por quê")]
    public async Task ListarAsync_ComPareceres_SituacaoDeCadaUm()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarComPareceresAsync();

        IReadOnlyList<InscricaoComParecerDto> itens = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens;

        ParecerDaInscricaoAvaliadaDto vale = De(c, itens, Eliminada).Parecer!, antigo = De(c, itens, 0).Parecer!;
        (vale.Situacao.Codigo, vale.MotivoDeNaoValer?.Codigo).Should().Be(("VALE", null));
        (antigo.Situacao.Codigo, antigo.MotivoDeNaoValer?.Codigo).Should().Be(("DEIXOU_DE_VALER", "CALCULO_REFEITO"));
        vale.ItensDescumpridos.Should().Equal("4.2");
        vale.TemTextoComplementar.Should().BeTrue();
        vale.Motivo.MotivoId.Should().Be(c.Parecer.MotivoDesfavoravel);
    }

    [Fact(DisplayName = "O motivo aparece com a descrição da versão e do lugar em que o parecer foi dado, mesmo escolhido de novo com outra")]
    public async Task ListarAsync_MotivoEscolhidoDeNovo_DescricaoDoParecer()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        (Guid motivo, Guid outraVersao) = await c.EscolherDeNovoComOutraDescricaoAsync();
        CalculoDaClassificacao daOutraVersao = c.Parecer.NovoCalculo(
            ResultadosDaClassificacaoDeTeste.Concluida(c.Parecer.Pessoas[..6]), versaoId: outraVersao);
        c.ComPareceres(c.Parecer.ParecerAnterior(c.Parecer.Calculo, 0, motivo: motivo), c.Parecer.ParecerAnterior(daOutraVersao, 1, motivo: motivo));

        IReadOnlyList<InscricaoComParecerDto> itens = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens;

        De(c, itens, 0).Parecer!.Motivo.Descricao.Should().Be("Descrição da versão vigente");
        De(c, itens, 1).Parecer!.Motivo.Descricao.Should().Be("Descrição da versão seguinte");
    }

    [Theory(DisplayName = "Cada situação do parecer filtra as inscrições dela")]
    [InlineData(FiltroPelaSituacaoDoParecer.Vale, 1)]
    [InlineData(FiltroPelaSituacaoDoParecer.DeixouDeValer, 1)]
    [InlineData(FiltroPelaSituacaoDoParecer.SemParecer, 7)]
    [InlineData(FiltroPelaSituacaoDoParecer.Pendente, 8)]
    public async Task ListarIdentificadoresAsync_PorSituacao_SoAsDela(FiltroPelaSituacaoDoParecer situacao, int esperadas)
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarComPareceresAsync();

        PaginaDaConsulta<IdentificadorDaInscricaoAvaliadaDto> pagina =
            (await c.Consulta().ListarIdentificadoresAsync(c.Pedido(new(null, situacao, null)), default)).Value!;

        (pagina.Itens.Count, pagina.Total).Should().Be((esperadas, esperadas));
    }

    [Fact(DisplayName = "O grupo de causas filtra só quem tem exatamente as mesmas causas, e o sentido filtra os eliminados")]
    public async Task ListarIdentificadoresAsync_PorGrupoESentido_SoOsIguais()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        string grupo = De(c, (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens, Eliminada).GrupoDeCausas!;

        (await IdsAsync(c, new(null, null, grupo))).Should().BeEquivalentTo(c.Parecer.Pessoas[Eliminada..PorOutraCausa]);
        (await IdsAsync(c, new(SentidoDoMotivo.Desfavoravel, null, null))).Should().BeEquivalentTo(c.Parecer.Pessoas[Eliminada..(PorOutraCausa + 1)]);
        (await IdsAsync(c, new(null, null, "desconhecido"))).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem recebe parecer entre duas páginas não faz a seguinte repetir nem pular inscrições")]
    public async Task ListarIdentificadoresAsync_ParecerEntreDuasPaginas_ContinuaDoMesmoLugar()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        FiltroDosPareceres pendentes = new(null, FiltroPelaSituacaoDoParecer.Pendente, null);
        PaginaDaConsulta<IdentificadorDaInscricaoAvaliadaDto> primeira = (await c.Consulta().ListarIdentificadoresAsync(c.Pedido(pendentes, limite: 3), default)).Value!;
        c.ComPareceres([.. new[] { 8, 7, 6 }.Select(pessoa => c.Parecer.ParecerAnterior(c.Parecer.Calculo, pessoa))]);

        PaginaDaConsulta<IdentificadorDaInscricaoAvaliadaDto> segunda =
            (await c.Consulta().ListarIdentificadoresAsync(c.Pedido(pendentes, limite: 3, apos: primeira.Proximo), default)).Value!;

        segunda.Itens.Select(static item => item.InscricaoId).Should().Equal(c.Parecer.Pessoas[5], c.Parecer.Pessoas[4], c.Parecer.Pessoas[3]);
    }

    [Fact(DisplayName = "A inscrição fora da competência da banca não aparece na lista nem nos totais")]
    public async Task ListarESituar_InscricaoForaDoAlcance_NaoConta()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Alcancar(c.Parecer.Pessoas[..Eliminada]);

        PaginaDaConsulta<InscricaoComParecerDto> pagina = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!;
        PareceresDoCalculo situacao = await c.SituacaoAsync();

        pagina.Itens.Select(static item => item.InscricaoId).Should().BeEquivalentTo(c.Parecer.Pessoas[..Eliminada]);
        (pagina.Total, situacao.Totais.Inscricoes, situacao.Grupos.Count).Should().Be((Eliminada, Eliminada, 0));
    }

    [Fact(DisplayName = "Sem a permissão ou sem a designação na banca, nada é lido, e a recusa da consulta e a da releitura ficam registradas")]
    public async Task Consultar_SemPermissaoOuDesignacao_NaoLe()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();

        foreach (DecisoesDeAcessoDeTeste pessoa in (DecisoesDeAcessoDeTeste[])[new("sem-permissao"), new("sem-designacao", PermissaoSelecao.InscricoesEmitirParecerDeClassificacao)])
        {
            c.Entrar(pessoa);
            (await c.Consulta().ListarAsync(c.Pedido(), default)).IsFailure.Should().BeTrue();
            (await c.Releitura().RelerAsync(c.PedidoDaReleitura(0), default)).IsFailure.Should().BeTrue();
            await c.Acesso.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
            await c.Acesso.Received(2).RegistrarDesfechoAsync(Arg.Is<IReadOnlyList<DecisaoDeAcesso>>(static decisoes =>
                decisoes.Count == 1 && decisoes[0].Resultado != ResultadoDoAcesso.Permitido), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        }

        await c.Parecer.Calculos.DidNotReceiveWithAnyArgs().LerAsync(default, default, default!, default);
    }

    [Fact(DisplayName = "O acesso é registrado para cada inscrição mostrada na página, e não para as outras")]
    public async Task ListarAsync_Pagina_RegistraSoAsMostradas()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();

        await c.Consulta().ListarAsync(c.Pedido(limite: 2), default);

        await c.Acesso.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { c.Parecer.Pessoas[8], c.Parecer.Pessoas[7] })), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O cálculo que já tem um mais recente é recusado; o que não existe e o de outra fase são tratados como inválidos")]
    public async Task ListarAsync_CalculoQueNaoServe_Recusa()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        PedidoDeConsulta pedido = c.Pedido();
        (await c.Consulta().ListarAsync(pedido with { CalculoId = Guid.NewGuid() }, default)).Errors.Single().Error.Code
            .Should().Be(ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido);
        c.Parecer.MaisRecente(Guid.NewGuid());

        (await c.Consulta().ListarAsync(pedido, default)).Errors.Single().Error.Code.Should().Be(ParecerDaClassificacaoErrorCodes.CalculoSubstituido);

        c.Parecer.Calcular(ResultadosDaClassificacaoDeTeste.Concluida(c.Parecer.Pessoas[..6]), $"fase:{Guid.NewGuid():D}|RESULTADO_CLASSIFICACAO|-");
        (await c.Consulta().ListarAsync(c.Pedido(), default)).Errors.Single().Error.Code
            .Should().Be(ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido);
    }

    [Fact(DisplayName = "A situação conta os pareceres e agrupa os eliminados pelas mesmas causas")]
    public async Task SituacaoAsync_ComPareceres_TotaisEGrupos()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarComPareceresAsync();

        PareceresDoCalculo situacao = await c.SituacaoAsync();

        situacao.Recusa.Should().BeNull();
        situacao.Totais.Should().Be(new TotaisDosPareceresDto(9, 1, 7, 1));
        situacao.Grupos.Select(static grupo => (grupo.Inscricoes, grupo.Pendentes)).Should().Equal((3, 2), (1, 1));
    }

    [Fact(DisplayName = "O cálculo que o registro do parecer recusaria diz que não aceita parecer, com o mesmo motivo")]
    public async Task SituacaoAsync_CalculoSubstituido_MesmaRecusaDoRegistro()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Parecer.MaisRecente(Guid.NewGuid());

        PareceresDoCalculo situacao = await c.SituacaoAsync();
        Result<ReciboDosPareceresDto> registro = await c.Parecer.Emissao().EmitirAsync(c.Parecer.Comando([0]), CenarioDoParecerDaClassificacao.Instante, default);

        registro.Errors.Should().Contain(recusa => recusa.Error == situacao.Recusa);
    }

    [Fact(DisplayName = "O resultado publicado não aceita parecer, com o erro que o registro daria, mesmo que o cálculo também tenha sido substituído")]
    public async Task SituacaoAsync_ResultadoPublicado_NaoAceitaParecer()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Parecer.MaisRecente(Guid.NewGuid());

        (await c.SituacaoAsync(publicado: true)).Recusa!.Code.Should().Be(ParecerDaInscricaoErrorCodes.ResultadoJaPublicado);
    }

    private static InscricaoComParecerDto De(CenarioDaConsultaDosPareceres c, IReadOnlyList<InscricaoComParecerDto> itens, int pessoa) =>
        itens.Single(item => item.InscricaoId == c.Parecer.Pessoas[pessoa]);

    private static async Task<IEnumerable<Guid>> IdsAsync(CenarioDaConsultaDosPareceres c, FiltroDosPareceres filtro) =>
        (await c.Consulta().ListarIdentificadoresAsync(c.Pedido(filtro), default)).Value!.Itens.Select(static item => item.InscricaoId);
}
