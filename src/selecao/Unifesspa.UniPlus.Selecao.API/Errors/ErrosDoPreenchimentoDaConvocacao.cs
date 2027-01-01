namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas do que a pessoa convocada preenche.</summary>
internal static class ErrosDoPreenchimentoDaConvocacao
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(PreenchimentoDaConvocacaoErrorCodes.ConvocacaoNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.preenchimento_da_convocacao.convocacao_nao_encontrada", "Convocação não encontrada")),
        new(PreenchimentoDaConvocacaoErrorCodes.FormularioNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.preenchimento_da_convocacao.formulario_nao_encontrado", "A convocação não pede este formulário")),
        new(PreenchimentoDaConvocacaoErrorCodes.RascunhoSoAntesDoEnvio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.preenchimento_da_convocacao.rascunho_so_antes_do_envio", "O formulário já foi enviado")),
        new(PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.preenchimento_da_convocacao.enviado_em_outra_convocacao", "O formulário foi enviado em outra convocação")),
        new(PreenchimentoDaConvocacaoErrorCodes.ExigenciaSemDecisao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.preenchimento_da_convocacao.exigencia_sem_decisao", "Falta um dado para saber se o documento é exigido")),
        new(PreenchimentoDaConvocacaoErrorCodes.VinculoNaoVerificado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.preenchimento_da_convocacao.vinculo_nao_verificado", "Vínculo de graduação ainda não verificado")),
        new(PreenchimentoDaConvocacaoErrorCodes.EmailNaoConfirmado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.preenchimento_da_convocacao.email_nao_confirmado", "Endereço não confirmado")),
        new(PreenchimentoDaConvocacaoErrorCodes.CadastroEmAnalise, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.preenchimento_da_convocacao.cadastro_em_analise", "Cadastro em análise")),
    ];
}
