namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

public sealed record ListarEdicoesDoEnemQuery(Guid ProcessoSeletivoId, Guid EtapaProcessoId)
    : IQuery<Result<IReadOnlyList<EdicaoDoEnemDto>>>;

/// <summary>
/// Lista as edições do ENEM da etapa com a situação da consulta ao INEP. Cada edição se decide pela banca que a configuração
/// vigente aponta para ela: a edição sem banca resolvida, ou em que a pessoa não pode consultar os envios do INEP, é omitida,
/// com o que a ela se refere (inscrições, último envio e ocorrências).
/// </summary>
public static class ListarEdicoesDoEnemQueryHandler
{
    public static async Task<Result<IReadOnlyList<EdicaoDoEnemDto>>> Handle(
        ListarEdicoesDoEnemQuery query, ResolvedorDoEscopoDeNotasDoEnem escopos,
        ILeitorDasEdicoesDoEnem leitor, ILeitorDosConflitosDoRetornoDoInep conflitos, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(leitor);
        ArgumentNullException.ThrowIfNull(conflitos);
        ArgumentNullException.ThrowIfNull(verificador);
        Result<EscopoDaEtapaDoEnem> resultado = await escopos.ResolverDaEtapaAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, true, cancellationToken).ConfigureAwait(false);
        return resultado.IsFailure
            ? Result<IReadOnlyList<EdicaoDoEnemDto>>.Failure(resultado.Error!)
            : await ListarAsync(query, resultado.Value!, leitor, conflitos, verificador, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<IReadOnlyList<EdicaoDoEnemDto>>> ListarAsync(
        ListarEdicoesDoEnemQuery query, EscopoDaEtapaDoEnem escopo, ILeitorDasEdicoesDoEnem leitor,
        ILeitorDosConflitosDoRetornoDoInep conflitos, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        string[] codigos = await EdicoesQueAPessoaConsultaAsync(query, escopo, verificador, cancellationToken).ConfigureAwait(false);
        if (codigos.Length == 0) return Result<IReadOnlyList<EdicaoDoEnemDto>>.Success([]);
        IReadOnlyList<ResumoDaEdicaoDoEnem> resumos = await leitor.ResumirAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, codigos, cancellationToken).ConfigureAwait(false);
        Dictionary<string, ResumoDaEdicaoDoEnem> porEdicao = resumos.ToDictionary(r => r.EdicaoCodigo, StringComparer.Ordinal);
        return Result<IReadOnlyList<EdicaoDoEnemDto>>.Success(
            await MontarEdicoesAsync(query, escopo, conflitos, codigos, porEdicao, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<IReadOnlyList<EdicaoDoEnemDto>> MontarEdicoesAsync(ListarEdicoesDoEnemQuery query,
        EscopoDaEtapaDoEnem escopo, ILeitorDosConflitosDoRetornoDoInep conflitos, string[] codigos,
        Dictionary<string, ResumoDaEdicaoDoEnem> resumos, CancellationToken cancellationToken)
    {
        List<EdicaoDoEnemDto> itens = [];
        foreach (string codigo in codigos)
        {
            IReadOnlyList<ConflitoDoRetornoDoInep> encontrados = await conflitos.ListarAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, codigo, cancellationToken).ConfigureAwait(false);
            int total = ConflitoDoRetornoDoInepMontador.Montar(encontrados, escopo.Configuracao, false, query.EtapaProcessoId, EdicaoDoEnemDaNota.De(codigo).Ano, DadosDosCandidatosDoConflito.Vazio, false)
                .Where(c => c.Situacao.Pendente).Select(c => c.Candidato.InscricaoId).Distinct().Count();
            itens.Add(MontarDto(resumos[codigo], escopo.Inscricao, total));
        }
        return itens;
    }

    private static async Task<string[]> EdicoesQueAPessoaConsultaAsync(
        ListarEdicoesDoEnemQuery query, EscopoDaEtapaDoEnem escopo, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        List<string> consultadas = [];
        foreach (string codigo in CodigosDasEdicoes(escopo))
        {
            if (await PodeConsultarAsync(query, escopo, codigo, verificador, cancellationToken).ConfigureAwait(false))
            {
                consultadas.Add(codigo);
            }
        }

        return [.. consultadas];
    }

    private static IEnumerable<string> CodigosDasEdicoes(EscopoDaEtapaDoEnem escopo) =>
        escopo.Configuracao.Coleta.OpcoesDeclaradas
            .Where(o => string.Equals(o.DadoCodigo, EdicaoDoEnem.Dado, StringComparison.Ordinal)).Select(o => o.Codigo);

    private static async Task<bool> PodeConsultarAsync(
        ListarEdicoesDoEnemQuery query, EscopoDaEtapaDoEnem escopo, string codigo, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        AtoAutorizadoDaBanca? ato = AtoAutorizadoDaBanca.DaConsultaAoInep(
            escopo.VersaoConfiguracaoId, escopo.Configuracao, query.EtapaProcessoId);
        return ato is not null
            && await CapacidadesNosAtosDoInep.PodeNoContextoAsync(
                verificador, query.ProcessoSeletivoId, ato, PermissaoSelecao.EnviosDoInepConsultar, cancellationToken)
                .ConfigureAwait(false) == ResultadoDoAcesso.Permitido;
    }

    private static EdicaoDoEnemDto MontarDto(ResumoDaEdicaoDoEnem resumo, JanelaDaInscricao? periodo, int pendentes)
    {
        ResumoDoUltimoEnvio? envio = resumo.UltimoEnvio;
        SituacaoDaConsultaDaEdicao consulta = ConsultaDoInepDaEdicao.Situar(resumo, periodo);
        SituacaoDaConsultaAoInepDto situacao = (SituacaoDaConsultaAoInepDto)consulta.Situacao;
        UltimoEnvioDaEdicaoDto? ultimo = envio is null ? null : new(envio.Id, envio.GeradoEm,
            envio.TotalDeCpfs, envio.TotalDePartes, consulta.UltimoEnvioDepoisDoEncerramento);
        return new(resumo.EdicaoCodigo, resumo.TotalDeInscricoes, periodo?.Fim,
            situacao, ultimo, resumo.PartesRecebidas, resumo.TotalDeOcorrencias, pendentes);
    }
}
