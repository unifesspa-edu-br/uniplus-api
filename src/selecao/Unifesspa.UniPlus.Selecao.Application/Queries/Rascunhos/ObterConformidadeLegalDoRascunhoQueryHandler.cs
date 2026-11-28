namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using DTOs;

using Kernel.Results;

using ProcessosSeletivos;

using Services;
using Services.Rascunhos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Handler do <see cref="ObterConformidadeLegalDoRascunhoQuery"/>. O acesso é decidido antes de qualquer leitura do documento. A
/// identificação pode estar incompleta: só o que a consulta precisa dela a recusa, e a recusa do tipo de processo e a do dia de
/// referência se somam. Com o tipo declarado, a consulta responde mesmo sem nome ou sem unidade.
/// </summary>
public static class ObterConformidadeLegalDoRascunhoQueryHandler
{
    public static async Task<Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>>> Handle(
        ObterConformidadeLegalDoRascunhoQuery query,
        IRascunhoDeProcessoSeletivoRepository rascunhos,
        IVerificadorDeAcesso verificador,
        LeituraDoInstanteDoComando instantes,
        ConfiguracaoDoRascunhoAPublicar montagem,
        ConsultaDaConformidadeLegal consulta,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(rascunhos);
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(instantes);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(consulta);

        return await ConsultarDoRascunhoAsync(query, rascunhos, verificador, instantes, montagem, consulta, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>>> ConsultarDoRascunhoAsync(
        ObterConformidadeLegalDoRascunhoQuery query,
        IRascunhoDeProcessoSeletivoRepository rascunhos,
        IVerificadorDeAcesso verificador,
        LeituraDoInstanteDoComando instantes,
        ConfiguracaoDoRascunhoAPublicar montagem,
        ConsultaDaConformidadeLegal consulta,
        CancellationToken cancellationToken)
    {
        Result<ConfiguracaoDoRascunhoLida> lida = await LeituraDoRascunhoAcessivel
            .LerConfiguracaoAsync(query.Id, rascunhos, verificador, instantes, montagem, cancellationToken)
            .ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>>.ValidationFailure(lida.Errors);
        }

        Result<ConformidadeLegalProcessoSeletivoDto> conformidade = await ConsultarAsync(
            lida.Value!.Configuracao, query, consulta, cancellationToken).ConfigureAwait(false);

        return conformidade.IsFailure
            ? Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>>.ValidationFailure(conformidade.Errors)
            : Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>>.Success(new(conformidade.Value!, lida.Value.Revisao));
    }

    private static async Task<Result<ConformidadeLegalProcessoSeletivoDto>> ConsultarAsync(
        ConfiguracaoDoRascunho configuracao, ObterConformidadeLegalDoRascunhoQuery query, ConsultaDaConformidadeLegal consulta, CancellationToken cancellationToken)
    {
        ProcessoSeletivo processo = configuracao.Processo;
        ConfiguracaoDeclarada declaracao = configuracao.Origem.DeclaracaoConferida(processo);
        Result<DateOnly> dia = consulta.DiaDaConsulta(processo, declaracao.Identidade.OrigemCandidatos, query.DataReferencia, periodoInscricaoInformado: null);
        FieldError[] recusas = [.. IdentificacaoNaConformidadeLegal.RecusasDoTipoDeProcesso(declaracao), .. dia.Errors];

        return recusas.Length > 0
            ? Result<ConformidadeLegalProcessoSeletivoDto>.ValidationFailure(recusas)
            : await consulta.AvaliarAsync(processo, declaracao.Identidade.TipoProcesso!.Codigo, dia.Value, cancellationToken).ConfigureAwait(false);
    }
}
