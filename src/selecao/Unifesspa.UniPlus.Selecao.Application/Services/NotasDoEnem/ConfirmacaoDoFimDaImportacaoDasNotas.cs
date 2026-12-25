namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>A confirmação que passou a valer e se foi este pedido que a gravou.</summary>
public sealed record RegistroDaImportacaoConfirmada(ConfirmacaoDaImportacaoDasNotasDto Confirmacao, bool Nova);

/// <summary>
/// Registra que a importação das notas do ENEM da etapa terminou. Quando já há confirmação que vale e nada impede, devolve a que existe,
/// sem gravar.
/// </summary>
/// <remarks>Não trava: quem chama mantém a trava do processo, a do cálculo da classificação e a da banca desde antes de qualquer leitura.</remarks>
public sealed class ConfirmacaoDoFimDaImportacaoDasNotas(ConfiguracaoVigenteDoProcesso configuracoes,
    ConferenciaDoCalculoDaClassificacao conferencia, IConfirmacoesDaImportacaoDasNotasRepository confirmacoes,
    IVerificadorDeAcesso verificador, IUnitOfWork unidade, IUserContext usuario, TimeProvider relogio)
{
    internal async Task<Result<RegistroDaImportacaoConfirmada>> ConfirmarAsync(
        ConfirmarImportacaoDasNotasCommand command, CancellationToken cancellationToken)
    {
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(command.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<RegistroDaImportacaoConfirmada>.Failure(vigente.Error!);
        if (command.AtoAutorizado.RecusaPorConfiguracaoAlterada(vigente.Value!.VersaoConfiguracaoId) is { } mudou)
            return Result<RegistroDaImportacaoConfirmada>.Failure(mudou);
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, command.AtoAutorizado, command.ProcessoSeletivoId,
            PermissaoSelecao.NotasEnemImportar.Requisito, cancellationToken).ConfigureAwait(false))
            return Result<RegistroDaImportacaoConfirmada>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        return await ConferirEGravarAsync(command, vigente.Value, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<RegistroDaImportacaoConfirmada>> ConferirEGravarAsync(ConfirmarImportacaoDasNotasCommand command,
        ConfiguracaoVigente vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<CalculoConferido> conferido = await conferencia.ConferirAsync(command.ProcessoSeletivoId,
            PublicacaoDoResultadoDaClassificacao.ItemDoPrimeiroResultado(vigente.Configuracao), vigente, instante, cancellationToken).ConfigureAwait(false);
        if (conferido.IsFailure) return Result<RegistroDaImportacaoConfirmada>.Failure(conferido.Error!);
        IReadOnlyList<DomainError> impedimentos = conferido.Value!.ImpedimentosDaConfirmacao(vigente.Configuracao.Vagas);
        if (impedimentos.Count > 0)
            return Result<RegistroDaImportacaoConfirmada>.ValidationFailure([.. impedimentos.Select(static recusa => new FieldError(null, recusa))]);
        return conferido.Value.ConfirmacaoQueVale is { } existente
            ? Resposta(existente, nova: false)
            : await GravarAsync(command, ResumoDoQueSeCalcularia(vigente, conferido.Value), instante, cancellationToken).ConfigureAwait(false);
    }

    private static string? ResumoDoQueSeCalcularia(ConfiguracaoVigente vigente, CalculoConferido conferido) =>
        conferido.ImpedimentosAlemDaConfirmacao(vigente.Configuracao.Vagas).Count == 0 && conferido.Entradas is { } entradas
            ? ResumoDasEntradas.De(vigente.VersaoConfiguracaoId, entradas.Pessoas)
            : null;

    private async Task<Result<RegistroDaImportacaoConfirmada>> GravarAsync(ConfirmarImportacaoDasNotasCommand command,
        string? resumo, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = ConfirmacaoDaImportacaoDasNotas.Registrar(command.ProcessoSeletivoId,
            command.EtapaProcessoId, command.AtoAutorizado.Origem, new(usuario.UserId!, usuario.NomeCompleto, instante), resumo);
        confirmacoes.Adicionar(confirmacao);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Resposta(confirmacao, nova: true);
    }

    private static Result<RegistroDaImportacaoConfirmada> Resposta(ConfirmacaoDaImportacaoDasNotas confirmacao, bool nova) =>
        Result<RegistroDaImportacaoConfirmada>.Success(new(new(confirmacao.Id, confirmacao.ConfirmadaEm), nova));
}
