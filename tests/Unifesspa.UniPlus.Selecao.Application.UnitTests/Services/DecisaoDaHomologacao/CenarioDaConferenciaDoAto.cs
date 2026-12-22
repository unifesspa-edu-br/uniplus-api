namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDaConferenciaDoAto
{
    internal readonly CenarioDaApuracaoDaHomologacao Apuracao = new();
    internal readonly IMotivoDeDecisaoDoProcessoRepository Motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    internal readonly IFasesIniciadasDoProcesso Fases = Substitute.For<IFasesIniciadasDoProcesso>();
    internal readonly IVerificadorDeAcesso Acesso = Substitute.For<IVerificadorDeAcesso>();
    internal AtoAutorizadoDaBanca Ato { get; private set; } = null!;

    internal async Task PrepararAsync(bool semRegra = false, bool semResultado = false)
    {
        await Apuracao.PrepararAsync(semRegra ? null : CenarioDaApuracaoDaHomologacao.Regra(), semResultado ? [] : [Apuracao.Preliminar, Apuracao.Definitivo], semValidacao: semResultado);
        Guid fase = Apuracao.Fase.TipoFaseOrigemId;
        Guid versao = Apuracao.VersaoId;
        Ato = new(versao, new UnidadeDaFase(Apuracao.Fase.Id, Guid.NewGuid()), fase, VinculosDaBanca.From(Apuracao.Fase.Id, Guid.NewGuid(), null, versao).Value!);
        Fases.ObterInicioAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(new InicioDasFases([], new([], [], [], [], [], [])));
        Permitir();
    }

    internal void UsarOutraFase() => Ato = new(Ato.VersaoConfiguracaoId, Ato.Fase, Guid.NewGuid(), Ato.Vinculos);

    internal void Permitir() => Acesso.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
        .Returns(c => DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Permitido, c.Arg<PermissionRequirement>(), c.Arg<ResourceContext?>()));

    internal void Negar() => Acesso.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
        .Returns(c => DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, c.Arg<PermissionRequirement>(), c.Arg<ResourceContext?>()));

    internal MotivoDeDecisaoDoProcesso Escolha(SentidoDoMotivo sentido, bool outraFase = false, bool outroTipo = false)
    {
        TipoMotivoDeDecisao tipo = outroTipo ? TipoMotivoDeDecisao.Classificacao : TipoMotivoDeDecisao.HomologacaoDasInscricoes;
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(tipo.Codigo(), "MOTIVO_TESTE", "Descrição do motivo", null, sentido)).Value!;
        return MotivoDeDecisaoDoProcesso.Copiar(Apuracao.ProcessoId, LugarDaDecisao.DaFase(outraFase ? Guid.NewGuid() : Ato.TipoFaseOrigemId), origem, 1, null);
    }

    internal void Disponibilizar(params MotivoDeDecisaoDoProcesso[] escolhas) =>
        Motivos.ListarDaVersaoPublicadaAsync(Apuracao.ProcessoId, Apuracao.NumeroDaVersao, Arg.Any<CancellationToken>()).Returns(escolhas);

    internal void AnteriorPendente()
    {
        FaseDaVersaoPublicada anterior = Fase(Guid.NewGuid(), 1);
        FaseDaVersaoPublicada seguinte = Fase(Ato.TipoFaseOrigemId, 2);
        FasesDaVersaoPublicada versao = new(Apuracao.VersaoId, CenarioDosProdutosPrevistos.Agora.AddDays(-1), null, [anterior, seguinte]);
        Fases.ObterInicioAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(new InicioDasFases([versao], new([], [], [], [], [], [])));
    }

    private static FaseDaVersaoPublicada Fase(Guid origem, int ordem) => new()
    {
        Id = Guid.NewGuid(),
        TipoFaseOrigemId = origem,
        Codigo = "FASE",
        TipoFaseNome = "Fase",
        Periodo = new(null, null),
        Posicao = new(ordem, false),
    };

    internal Task<CondicoesDoAto> ConferirAsync(Guid motivo, string? resultado = "DEFERIDA", string? texto = null)
    {
        CenarioDosProdutosPrevistos produtos = Apuracao.Produtos;
        ConferenciaDasCondicoesDoAto conferencia = new(new(new(produtos.Processos, produtos.Codecs)), Apuracao.Resolvedor(), new(Motivos), Fases, Acesso);
        return conferencia.ConferirAsync(PedidoDaDecisao.De(resultado, motivo, [], texto), Ato, Apuracao.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None);
    }
}
