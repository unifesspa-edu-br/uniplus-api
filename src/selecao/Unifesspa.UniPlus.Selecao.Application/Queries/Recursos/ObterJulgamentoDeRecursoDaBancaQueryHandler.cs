namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Wolverine.Attributes;

/// <summary>
/// Um julgamento da banca, para quem o julga. O acesso ao ato já foi decidido na borda. Nada trava o processo: o que a pessoa
/// pode fazer é conferido de novo em cada ato dela.
/// </summary>
public static class ObterJulgamentoDeRecursoDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<JulgamentoDeRecursoParaABancaDto>> Handle(
        ObterJulgamentoDeRecursoDaBancaQuery query, IJulgamentosDeRecurso julgamentos, MontagemDaAtuacaoNoJulgamento montagem,
        IVerificadorDeAcesso verificador, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(relogio);
        JulgamentoDeRecurso? julgamento = await julgamentos
            .ObterAsync(query.ProcessoSeletivoId, query.AtoAutorizado.Vinculos.BancaId, query.JulgamentoId, cancellationToken).ConfigureAwait(false);
        if (julgamento is null) { return Result<JulgamentoDeRecursoParaABancaDto>.Failure(JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado()); }
        DateTimeOffset agora = relogio.GetUtcNow();
        CondicoesDoJulgamento condicoes = await montagem.MontarAsync(julgamento, query.AtoAutorizado.Vinculos.BancaId, agora, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao = await montagem
            .ListarMotivosAsync(julgamento, condicoes.NumeroDaVersaoRegente, cancellationToken).ConfigureAwait(false);
        bool conduz = await ConduzAsync(verificador, query, condicoes, cancellationToken).ConfigureAwait(false);
        return Result<JulgamentoDeRecursoParaABancaDto>.Success(ProjecaoDoJulgamento.ParaABanca(julgamento, condicoes, daVersao, conduz, agora));
    }

    // A mesma conferência de quem propõe e decide: a forma da versão vigente e, quando a que rege decide de outra, também a dela.
    private static async Task<bool> ConduzAsync(IVerificadorDeAcesso verificador, ObterJulgamentoDeRecursoDaBancaQuery query,
        CondicoesDoJulgamento condicoes, CancellationToken cancellationToken)
    {
        PermissaoSelecao doAto = PermissaoDeConduzirOJulgamento.DoAto(query.AtoAutorizado);
        PermissaoSelecao daRegente = condicoes.Atuacao is { } atuacao ? PermissaoDeConduzirOJulgamento.DaAtuacao(atuacao) : doAto;
        return await PodeAsync(verificador, query, doAto, cancellationToken).ConfigureAwait(false)
            && (daRegente == doAto || await PodeAsync(verificador, query, daRegente, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<bool> PodeAsync(IVerificadorDeAcesso verificador, ObterJulgamentoDeRecursoDaBancaQuery query,
        PermissaoSelecao permissao, CancellationToken cancellationToken) =>
        await CapacidadesNosAtosDoInep.PodeNoContextoAsync(verificador, query.ProcessoSeletivoId, query.AtoAutorizado, permissao,
            cancellationToken).ConfigureAwait(false) is ResultadoDoAcesso.Permitido;
}
