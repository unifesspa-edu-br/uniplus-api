namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class LeituraDaSituacaoDosPeriodos(ICadastroDaBancaRepository cadastros,
    ConfiguracaoVigenteDoProcesso configuracoes, TimeProvider relogio)
{
    internal DateTimeOffset Agora() => relogio.GetUtcNow();

    internal async Task<Result<SituacaoDosPeriodosDto?>> LerAsync(ObterComposicaoDaBancaQuery consulta,
        ComposicaoDaBanca composicao, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, CadastroNaRevisao> lidos = await cadastros.ListarParaLeituraAsync(
            consulta.ProcessoId, [consulta.BancaId], cancellationToken).ConfigureAwait(false);
        if (!lidos.TryGetValue(consulta.BancaId, out CadastroNaRevisao? cadastro) || cadastro.Cadastro.PeriodosDeTrabalho.Count == 0)
            return Result<SituacaoDosPeriodosDto?>.Success(Situacao(SituacaoDosPeriodosDaBanca.SemPeriodoInformado, []));
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(consulta.ProcessoId, agora, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) { return Result<SituacaoDosPeriodosDto?>.Failure(vigente.Error!); }
        ComposicaoDeclarada? declarada = BancasResolvidasDaConfiguracao.Das(vigente.Value!.Configuracao)
            .NoLugar(consulta.BancaId, consulta.FaseId, consulta.EtapaId)?.Composicao;
        return Result<SituacaoDosPeriodosDto?>.Success(declarada is null ? null : Montar(cadastro.Cadastro, composicao, declarada));
    }

    private static SituacaoDosPeriodosDto Montar(CadastroDaBanca cadastro, ComposicaoDaBanca composicao, ComposicaoDeclarada declarada)
    {
        PeriodoComFaltasDto[] faltas = [.. cadastro.PeriodosDeTrabalho.OrderBy(static p => p.IniciaEm)
            .Select(p => DoPeriodo(p, composicao, declarada)).Where(static p => p.Faltas.Count > 0)];
        return Situacao(faltas.Length == 0 ? SituacaoDosPeriodosDaBanca.Completa : SituacaoDosPeriodosDaBanca.ComFaltas, faltas);
    }

    private static PeriodoComFaltasDto DoPeriodo(PeriodoDeTrabalhoDaBanca periodo, ComposicaoDaBanca composicao, ComposicaoDeclarada declarada) =>
        new(periodo.NumeroDaChamada, periodo.IniciaEm, periodo.TerminaEm,
            [.. composicao.FaltasDurante(declarada, periodo.IniciaEm, periodo.TerminaEm)
                .Select(static trecho => new TrechoComFaltaDto(trecho.Inicio, trecho.Fim, trecho.Falta.Titulares, trecho.Falta.Presidencia))]);

    private static SituacaoDosPeriodosDto Situacao(SituacaoDosPeriodosDaBanca situacao, IReadOnlyList<PeriodoComFaltasDto> faltas) =>
        new(CodigoComRotulo<SituacaoDosPeriodosDaBanca>.De(situacao), faltas);
}
