namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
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
        IVerificadorDeAcesso verificador, TimeProvider relogio, ICifradorDeTextoSensivel cifrador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(cifrador);
        JulgamentoDeRecurso? julgamento = await julgamentos
            .ObterAsync(query.ProcessoSeletivoId, query.AtoAutorizado.Vinculos.BancaId, query.JulgamentoId, cancellationToken).ConfigureAwait(false);
        return julgamento is null
            ? Result<JulgamentoDeRecursoParaABancaDto>.Failure(JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado())
            : await ResponderAsync(query, julgamento, montagem, verificador, relogio.GetUtcNow(), cifrador, cancellationToken)
                .ConfigureAwait(false);
    }

    // A banca que não pode julgar o recurso recebe a resposta de quem não tem permissão, e nada do julgamento vai na resposta.
    private static async Task<Result<JulgamentoDeRecursoParaABancaDto>> ResponderAsync(ObterJulgamentoDeRecursoDaBancaQuery query,
        JulgamentoDeRecurso julgamento, MontagemDaAtuacaoNoJulgamento montagem, IVerificadorDeAcesso verificador, DateTimeOffset agora,
        ICifradorDeTextoSensivel cifrador, CancellationToken cancellationToken)
    {
        CondicoesDoJulgamento condicoes = await montagem
            .MontarAsync(julgamento, query.AtoAutorizado.Vinculos.BancaId, agora, cancellationToken).ConfigureAwait(false);
        return condicoes.BancaImpedida
            ? Result<JulgamentoDeRecursoParaABancaDto>.Failure(AcessoAoProcesso.NaoEncontrado())
            : Result<JulgamentoDeRecursoParaABancaDto>.Success(await MontarRespostaAsync(
                query, julgamento, (montagem, condicoes), verificador, agora, cifrador, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<JulgamentoDeRecursoParaABancaDto> MontarRespostaAsync(ObterJulgamentoDeRecursoDaBancaQuery query,
        JulgamentoDeRecurso julgamento, (MontagemDaAtuacaoNoJulgamento Montagem, CondicoesDoJulgamento Condicoes) montado,
        IVerificadorDeAcesso verificador, DateTimeOffset agora, ICifradorDeTextoSensivel cifrador, CancellationToken cancellationToken)
    {
        (MontagemDaAtuacaoNoJulgamento montagem, CondicoesDoJulgamento condicoes) = montado;
        IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao = await montagem
            .ListarMotivosAsync(julgamento, condicoes.NumeroDaVersaoRegente, cancellationToken).ConfigureAwait(false);
        bool conduz = await ConduzAsync(verificador, query, condicoes, cancellationToken).ConfigureAwait(false);
        JulgamentoDeRecursoParaABancaDto consulta = ProjecaoDoJulgamento.ParaABanca(julgamento, condicoes, daVersao, conduz, agora);
        return await DecisaoEDevolucaoNaConsulta.IncluirAsync(consulta, julgamento, daVersao, cifrador, cancellationToken).ConfigureAwait(false);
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
