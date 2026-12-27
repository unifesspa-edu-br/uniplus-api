namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

internal static class ErrosDaManifestacaoDeInteresse
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ManifestacaoDeInteresseErrorCodes.CodigoDesconhecido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.manifestacao_de_interesse.codigo_desconhecido", "Manifestação de interesse desconhecida")),
        new(ManifestacaoDeInteresseErrorCodes.NaoPrevista, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.manifestacao_de_interesse.nao_prevista", "O processo seletivo não prevê manifestação de interesse")),
        new(ManifestacaoDeInteresseErrorCodes.FaseSemChamadas, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.manifestacao_de_interesse.fase_sem_chamadas", "A fase não é organizada em chamadas")),
        new(ManifestacaoDeInteresseErrorCodes.ChamadaNaoAdmitida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.manifestacao_de_interesse.chamada_nao_admitida", "A chamada não recebe manifestação de interesse")),
        new(ManifestacaoDeInteresseErrorCodes.PrazoNaoDefinido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.manifestacao_de_interesse.prazo_nao_definido", "Prazo da manifestação de interesse não definido")),
        new(ManifestacaoDeInteresseErrorCodes.PrazoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.manifestacao_de_interesse.prazo_nao_encontrado", "A chamada ainda não tem prazo de manifestação de interesse")),
        new(ManifestacaoDeInteresseErrorCodes.InscricaoJaConvocada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.manifestacao_de_interesse.inscricao_ja_convocada", "A inscrição já foi convocada")),
        new(ManifestacaoDeInteresseErrorCodes.PrazoAindaNaoAberto, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.manifestacao_de_interesse.prazo_ainda_nao_aberto", "O prazo da manifestação de interesse ainda não começou")),
        new(ManifestacaoDeInteresseErrorCodes.PrazoEncerrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.manifestacao_de_interesse.prazo_encerrado", "O prazo da manifestação de interesse terminou")),
        new(ManifestacaoDeInteresseErrorCodes.PrazoComFimNaoPosterior, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.manifestacao_de_interesse.prazo_com_fim_nao_posterior", "O fim do prazo deve ser posterior ao início")),
        new(ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.manifestacao_de_interesse.prazo_iniciado_so_pode_ser_adiado", "O prazo que já começou só pode ser adiado")),
    ];
}
