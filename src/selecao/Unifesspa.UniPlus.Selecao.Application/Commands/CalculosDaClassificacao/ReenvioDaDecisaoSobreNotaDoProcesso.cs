namespace Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

public sealed class ReenvioDaDecisaoSobreNotaDoProcesso(IProcessoSeletivoRepository processos, ConfiguracaoVigenteDoProcesso configuracoes,
    INotasDaDecisaoDeRecurso repositorio, AplicacaoDaDecisaoSobreNota aplicacao, IUnitOfWork unidade, TimeProvider relogio)
{
    internal async Task<Result<ReenvioDaDecisaoSobreNotaDto>> ReenviarAsync(ReenviarDecisaoSobreNotaCommand command,
        IUserContext usuario, CancellationToken cancellationToken)
    {
        await processos.TravarSemImpedirLinhasFilhasAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(command.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<ReenvioDaDecisaoSobreNotaDto>.Failure(vigente.Error!);
        if (vigente.Value!.VersaoConfiguracaoId != command.Item.VersaoConfiguracaoId)
            return Result<ReenvioDaDecisaoSobreNotaDto>.Failure(AtoAutorizadoDaBanca.ConfiguracaoMudou);
        DomainError? recusa = ConferenciaDaConfiguracaoDoCalculo.Conferir(vigente.Value.Configuracao, command.Item.ProdutoId)
            .Recusas.FirstOrDefault(e => e.Code == CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao);
        if (recusa is not null) return Result<ReenvioDaDecisaoSobreNotaDto>.Failure(recusa);
        return await RegistrarAsync(command, usuario, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ReenvioDaDecisaoSobreNotaDto>> RegistrarAsync(ReenviarDecisaoSobreNotaCommand command,
        IUserContext usuario, DateTimeOffset instante, CancellationToken ct)
    {
        Guid? julgamento = await repositorio.ObterJulgamentoDaDecisaoAsync(command.ProcessoSeletivoId, command.DecisaoId, ct).ConfigureAwait(false);
        if (julgamento is null) return Result<ReenvioDaDecisaoSobreNotaDto>.Failure(AcessoAoProcesso.NaoEncontrado());
        (ResultadoDoReenvioDaDecisao resultado, CausaDaDecisaoPorAplicar? causa) = await AplicarAsync(command, julgamento.Value, ct).ConfigureAwait(false);
        repositorio.Adicionar(ReenvioDaDecisaoSobreNota.Registrar(command.DecisaoId, GravacaoDaComposicao.Autor(usuario), instante, resultado, causa));
        await unidade.SalvarAlteracoesAsync(ct).ConfigureAwait(false);
        return Result<ReenvioDaDecisaoSobreNotaDto>.Success(new(CodigoComRotulo<ResultadoDoReenvioDaDecisao>.De(resultado),
            causa is { } c ? CodigoComRotulo<CausaDaDecisaoPorAplicar>.De(c) : null));
    }

    private async Task<(ResultadoDoReenvioDaDecisao, CausaDaDecisaoPorAplicar?)> AplicarAsync(
        ReenviarDecisaoSobreNotaCommand command, Guid julgamento, CancellationToken ct)
    {
        try
        {
            ResultadoDaAplicacaoDaNota resultado = await aplicacao.AplicarAsync(command.ProcessoSeletivoId, julgamento, command.DecisaoId, ct).ConfigureAwait(false);
            return resultado.Situacao switch
            {
                SituacaoDaAplicacaoDaNota.Aplicada => (ResultadoDoReenvioDaDecisao.Aplicada, null),
                SituacaoDaAplicacaoDaNota.JaProcessada => (ResultadoDoReenvioDaDecisao.JaAplicada, null),
                _ => (ResultadoDoReenvioDaDecisao.Impedida, CausaDoImpedimentoDaNota.De(resultado.Impedimento!)),
            };
        }
        catch (FalhaTecnicaNaAplicacaoDaNotaException) { return (ResultadoDoReenvioDaDecisao.Falhou, CausaDaDecisaoPorAplicar.FalhaTecnica); }
    }
}
