namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConvocadosDaBiopsicossocial;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um processo com uma etapa de avaliação biopsicossocial e uma de heteroidentificação, que também atende uma
/// modalidade fora da primeira. Quem consulta tem a permissão e a designação à banca biopsicossocial, até o teste mudar.
/// </summary>
internal sealed class CenarioDosConvocados
{
    internal const string Pcd = "LI_PCD";
    internal const string ForaDaAvaliacao = "LB_PPI";
    private const PermissaoSelecao Permissao = PermissaoSelecao.ConvocadosDaAvaliacaoBiopsicossocialConsultar;

    internal CenarioDosConvocados(bool publicar = true, bool comVotacao = false)
    {
        Biopsicossocial = comVotacao
            ? Dados.Declarar(BancaQueVota(), Pcd)
            : Dados.Banca("bio", TipoDeBanca.AvaliacaoBiopsicossocial, Pcd);
        Heteroidentificacao = Dados.Banca("hetero", TipoDeBanca.Heteroidentificacao, Pcd, ForaDaAvaliacao);
        Acesso = new DecisoesDeAcessoDeTeste("banca.ficticia", Permissao).DesignadaA(Biopsicossocial.Id);
        Dados.Dados.Processos.ObterVersaoVigenteAsync(Dados.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(_ => Dados.Dados.Vigente);
        if (publicar) Dados.ComEtapas(CenarioDaIndicacao.Etapa(1, Biopsicossocial), CenarioDaIndicacao.Etapa(2, Heteroidentificacao));
    }

    internal CenarioDaIndicacao Dados { get; } = new();

    internal BancaDaEtapa Biopsicossocial { get; }

    internal BancaDaEtapa Heteroidentificacao { get; }

    internal DecisoesDeAcessoDeTeste Acesso { get; set; }

    internal IVerificadorDeAcesso Verificador => Acesso.Verificador;

    internal FakeTimeProvider Relogio { get; } = new(CenarioDaIndicacao.Agora);

    internal LoggerCapturadoDeTeste<ApuracaoDosConvocadosDaBiopsicossocial> Log { get; } = new();

    /// <summary>Quem consulta com a permissão, sem designação a banca alguma.</summary>
    internal static DecisoesDeAcessoDeTeste ComAPermissao() => new("banca.ficticia", Permissao);

    internal ConvocacaoView QueInformou(params string[] tipos)
    {
        ConvocacaoView convocacao = Dados.Convocada(Pcd);
        Dados.ComDeficiencia(convocacao, tipos);
        return convocacao;
    }

    internal ConvocacaoView DeNome(string nome)
    {
        ConvocacaoView convocacao = Dados.Convocada(Pcd);
        Dados.ComNome(convocacao, nome);
        return convocacao;
    }

    internal Task<AcessoAChamadaDaBiopsicossocial> ExigirNaChamadaAsync(Guid? chamadaId = null) =>
        Autorizacao().ExigirNaChamadaAsync(Verificador, Dados.ProcessoId, chamadaId ?? Dados.ChamadaAtual.ChamadaId, CancellationToken.None);

    internal Task<ResultadoDoAcesso> ExigirAsync(Guid? processoId = null) =>
        Autorizacao().ExigirAsync(Verificador, processoId ?? Dados.ProcessoId, CancellationToken.None);

    internal Task<Result<DecisaoPermitida>> DecidirAsync(Guid? processoId = null) =>
        Autorizacao().DecidirAsync(processoId ?? Dados.ProcessoId, CancellationToken.None);

    /// <summary>A chamada que a primeira decisão liberou, sem deixar registro de que passou por ela.</summary>
    internal async Task<ChamadaDaBiopsicossocial> ChamadaLiberadaAsync() =>
        (await Chamadas().ObterAsync(Dados.ProcessoId, Dados.ChamadaAtual.ChamadaId, CancellationToken.None))!;

    internal async Task<Result<PaginaDeConvocadosDaBiopsicossocial>> ListarAsync(FiltrosDosConvocadosDaBiopsicossocial? filtros = null,
        int limite = 20, (string SortKey, Guid Id)? depois = null, bool incluirTotal = false) =>
        await ListarConvocadosDaBiopsicossocialQueryHandler.Handle(new(await ChamadaLiberadaAsync(), filtros ?? new(null, null, null),
            new(depois?.Id, depois?.SortKey, limite, PaginationDirection.Next), incluirTotal), Consulta(), CancellationToken.None);

    internal async Task<Result<ResumoDosConvocadosDaBiopsicossocialDto>> ResumirAsync() =>
        await ObterResumoDosConvocadosDaBiopsicossocialQueryHandler.Handle(new(await ChamadaLiberadaAsync()),
            new(Autorizacao(), Apuracao(), Dados.DadosDasPessoas()), CancellationToken.None);

    internal Task<Result<ChamadasDaBiopsicossocialDto>> ListarChamadasAsync() => ListarChamadasDaBiopsicossocialQueryHandler.Handle(
        new(Dados.ProcessoId), Autorizacao(), Chamadas(), CancellationToken.None);

    private static BancaDaEtapa BancaQueVota() => BancaDaEtapa.Criar(ChaveLocal.Criar("bio").Value!,
        TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AvaliacaoBiopsicossocial, Guid.CreateVersion7()), BancaQueAvaliaCadastrosDeTeste.Colegiada());

    private ConsultaDosConvocadosDaBiopsicossocial Consulta() =>
        new(Autorizacao(), Apuracao(), Dados.DadosDasPessoas(), new(Verificador), new PaginadorEmMemoria());

    private AcessoAosConvocadosDaBiopsicossocial Autorizacao() => new(Dados.Dados.Configuracoes, Chamadas(), Verificador, Relogio);

    private ApuracaoDosConvocadosDaBiopsicossocial Apuracao() => new(Dados.Apuracao(), Log);

    private ChamadasDaBiopsicossocial Chamadas() => new(Dados.Chamadas, Dados.Dados.Configuracoes, Dados.Convocacoes, Relogio);
}
