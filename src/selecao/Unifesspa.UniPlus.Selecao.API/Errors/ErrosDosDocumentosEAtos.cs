namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Recusas dos documentos enviados, dos anexos do edital e dos atos do processo.
/// </summary>
internal static class ErrosDosDocumentosEAtos
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        .. DoEnvioDoDocumentoAPublicar(),
        .. DaConferenciaDoDocumentoAPublicar(),
        .. DoEnvioDoDocumentoDaInscricao(),
        .. DaConferenciaDoDocumentoDaInscricao(),
        .. DosAnexosDoEdital(),
        .. DaConsultaEDoAtoAvulso(),
        .. DosDocumentosDoAto(),
        .. DoAtoCorrigido(),
        .. DaPublicacaoDoItemDoEdital(),
        .. DoAtoDaChamada(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoEnvioDoDocumentoAPublicar() =>
    [
        // Documento que o processo envia para publicar (PDF, DOCX ou ODT) — envio direto por URL
        // pré-assinada. NaoEncontrado é 404 (inexistente ou de outro processo); as demais são
        // recusas de validação (422).
        new(DocumentoAPublicarErrorCodes.NaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.documento_a_publicar.nao_encontrado", "Documento não encontrado")),
        new(DocumentoAPublicarErrorCodes.Publicado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_a_publicar.publicado", "O documento já foi publicado e não pode ser removido")),
        new(DocumentoAPublicarErrorCodes.NaoConfirmado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_a_publicar.nao_confirmado", MensagensDoDocumentoAPublicar.NaoConfirmado)),
        new(DocumentoAPublicarErrorCodes.StatusInvalidoParaConfirmacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_a_publicar.status_invalido_para_confirmacao", "Somente um documento pendente pode ser confirmado")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaConferenciaDoDocumentoAPublicar() =>
    [
        new(DocumentoAPublicarErrorCodes.TipoDeMidiaNaoAceito, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_a_publicar.tipo_de_midia_nao_aceito", "O tipo de mídia deve ser PDF, DOCX ou ODT")),
        new(DocumentoAPublicarErrorCodes.NomeArquivoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_a_publicar.nome_arquivo_invalido", "Nome do arquivo do documento inválido")),
        new(DocumentoAPublicarErrorCodes.FinalidadeInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_a_publicar.finalidade_invalida", "A finalidade do documento é obrigatória")),
        new(FiltroDeFinalidadeDosDocumentosAPublicar.CodigoDeErro, new DomainErrorMapping(StatusCodes.Status400BadRequest, "uniplus.selecao.documento_a_publicar.filtro_de_finalidade_invalido", "Finalidade do filtro de documentos a publicar inválida")),
        new(DocumentoAPublicarErrorCodes.FormatoNaoAceitoParaAFinalidade, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_a_publicar.formato_nao_aceito_para_a_finalidade", "O formato do documento não é aceito para a finalidade declarada")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoEnvioDoDocumentoDaInscricao() =>
    [
        // Documento que o candidato envia para atender uma exigência da inscrição — envio direto por URL
        // pré-assinada. Arquivo de outra pessoa responde 404 como o inexistente.
        new(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.documento_da_inscricao.exigencia_nao_encontrada", "Exigência não encontrada na versão da inscrição")),
        new(DocumentoDaInscricaoErrorCodes.ApresentacaoNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.documento_da_inscricao.apresentacao_nao_encontrada", "Apresentação não encontrada para a exigência")),
        new(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.documento_da_inscricao.arquivo_nao_encontrado", "Arquivo não encontrado na inscrição")),
        new(DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_da_inscricao.ocorrencia_invalida", "A ocorrência não confere com a exigência")),
        new(DocumentoDaInscricaoErrorCodes.ExigenciaUsaArquivoDeOutra, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_da_inscricao.exigencia_usa_arquivo_de_outra", "Esta exigência usa o arquivo enviado em outra")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaConferenciaDoDocumentoDaInscricao() =>
    [
        new(DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_da_inscricao.formato_nao_aceito_pela_exigencia", "O formato do arquivo não é aceito pela exigência")),
        new(DocumentoDaInscricaoErrorCodes.TamanhoExcedido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_da_inscricao.tamanho_excedido", "O arquivo excede o tamanho máximo da exigência")),
        new(DocumentoDaInscricaoErrorCodes.ArquivoVazio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_da_inscricao.arquivo_vazio", "O arquivo enviado está vazio")),
        new(DocumentoDaInscricaoErrorCodes.ObjetoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_da_inscricao.objeto_nao_encontrado", "Arquivo ainda não enviado ao armazenamento ou expirado")),
        new(DocumentoDaInscricaoErrorCodes.StatusInvalidoParaConfirmacao, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.documento_da_inscricao.status_invalido_para_confirmacao", "Somente um arquivo pendente pode ser confirmado")),
        new(DocumentoDaInscricaoErrorCodes.ETagObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_da_inscricao.etag_obrigatorio", "Falta a confirmação do envio do arquivo")),
        new(DocumentoDaInscricaoErrorCodes.ArquivoNaoVerificado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento_da_inscricao.arquivo_nao_verificado", "O arquivo ainda não foi verificado")),
        new(DocumentoDaInscricaoErrorCodes.InscricaoAlterada, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.documento_da_inscricao.inscricao_alterada", "A inscrição mudou enquanto o arquivo era processado", RetryableConflict: true)),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosAnexosDoEdital() =>
    [
        // Anexos do edital na publicação e na retificação.
        new(AnexoDoEditalErrorCodes.ListaIncompleta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.anexo_do_edital.lista_incompleta", "Lista de anexos incompleta")),
        new(AnexoDoEditalErrorCodes.NaoEncontrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.anexo_do_edital.nao_encontrado", "Documento do anexo não encontrado ou não pertence a este processo")),
        new(AnexoDoEditalErrorCodes.NaoConfirmado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.anexo_do_edital.nao_confirmado", MensagensDoDocumentoAPublicar.NaoConfirmado)),
        new(AnexoDoEditalErrorCodes.Repetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.anexo_do_edital.repetido", "O mesmo documento não pode constar duas vezes no edital")),
        new(AnexoDoEditalErrorCodes.FinalidadeIncompativel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.anexo_do_edital.finalidade_incompativel", "Somente um documento enviado como anexo do edital pode ser anexado ao edital")),
        new(AnexoDoEditalErrorCodes.NomeInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.anexo_do_edital.nome_invalido", "Nome do anexo inválido")),
        new(AnexoDoEditalErrorCodes.QuantidadeExcedida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.anexo_do_edital.quantidade_excedida", "O edital aceita no máximo 20 anexos")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaConsultaEDoAtoAvulso() =>
    [
        // Consulta de um ato: NaoEncontrado é 404 (inexistente ou de outro processo).
        new(AtoDoProcessoErrorCodes.NaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.ato_do_processo.nao_encontrado", "Ato do processo não encontrado")),
        // Ato avulso do processo e correção de ato publicado (ADR-0103; UNI-REQ-0155 e UNI-REQ-0156).
        new(AtoDoProcessoErrorCodes.CertameNaoDivulgado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.certame_nao_divulgado", "O processo ainda não tem página pública para receber o ato")),
        new(AtoDoProcessoErrorCodes.TipoCongelaConfiguracao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.tipo_congela_configuracao", "O tipo congela configuração e não é documento avulso")),
        new(AtoDoProcessoErrorCodes.TipoNaoPublicavelComoAvulso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.tipo_nao_publicavel_como_avulso", "O tipo não é publicável como documento avulso")),
        new(AtoDoProcessoErrorCodes.TipoExigeAtoCorrigido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.tipo_exige_ato_corrigido", "O tipo corrige sempre outro ato: informe o ato corrigido e o motivo")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosDocumentosDoAto() =>
    [
        new(AtoDoProcessoErrorCodes.DocumentoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.documento_nao_encontrado", "Documento do ato não encontrado ou não pertence a este processo")),
        new(AtoDoProcessoErrorCodes.DocumentoNaoConfirmado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.documento_nao_confirmado", MensagensDoDocumentoAPublicar.NaoConfirmado)),
        new(AtoDoProcessoErrorCodes.DocumentoNaoEnviadoComoDocumentoDeAto, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.documento_nao_enviado_como_documento_de_ato", "Somente um documento enviado para um ato pode ser usado no ato")),
        new(AtoDoProcessoErrorCodes.DocumentoPrincipalNaoEhPdf, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.documento_principal_nao_eh_pdf", "O documento principal do ato deve ser um PDF")),
        new(AtoDoProcessoErrorCodes.DocumentoRepetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.documento_repetido", "O mesmo documento não pode constar duas vezes no ato")),
        new(AtoDoProcessoErrorCodes.DocumentoJaUsadoEmOutroAto, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.documento_ja_usado_em_outro_ato", "O documento já foi usado em outro ato do processo")),
        new(AtoDoProcessoErrorCodes.AnexoNomeInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.anexo_nome_invalido", "Nome do anexo do ato inválido")),
        new(AtoDoProcessoErrorCodes.AnexoNomeRepetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.anexo_nome_repetido", "Dois anexos do ato têm o mesmo nome")),
        new(AtoDoProcessoErrorCodes.QuantidadeDeAnexosExcedida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.quantidade_de_anexos_excedida", "O ato aceita no máximo 22 anexos")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoAtoCorrigido() =>
    [
        new(AtoDoProcessoErrorCodes.AtoCorrigidoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.ato_corrigido_nao_encontrado", "O ato corrigido não é um ato publicado por um processo seletivo")),
        new(AtoDoProcessoErrorCodes.AtoCorrigidoDeOutroProcesso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.ato_corrigido_de_outro_processo", "O ato corrigido é de outro processo seletivo")),
        new(AtoDoProcessoErrorCodes.AtoCorrigidoDeOutraClasse, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.ato_corrigido_de_outra_classe", "O ato corrigido congela configuração e só se corrige por retificação do edital")),
        new(AtoDoProcessoErrorCodes.AtoCorrigidoJaCorrigido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.ato_corrigido_ja_corrigido", "O ato corrigido já foi corrigido; a cadeia de correção é linear")),
        new(AtoDoProcessoErrorCodes.AtoCorrigidoObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.ato_corrigido_obrigatorio", "Informe o ato corrigido: o motivo da correção só existe junto dele")),
        new(AtoDoProcessoErrorCodes.AtoCorrigidoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.ato_corrigido_invalido", "O ato corrigido informado é inválido")),
        new(AtoDoProcessoErrorCodes.MotivoDaCorrecaoObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.motivo_da_correcao_obrigatorio", "O motivo da correção é obrigatório quando o ato corrige outro")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoAtoDaChamada() =>
    [
        // Ato de convocação publicado com a chamada (UNI-REQ-0381).
        new(AtoDoProcessoErrorCodes.PublicadoComAChamada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.publicado_com_a_chamada", "O ato de convocação é publicado junto com a chamada")),
        new(AtoDoProcessoErrorCodes.ConvocacaoNaoDeclarada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.convocacao_nao_declarada", "O edital não prevê o ato de convocação na fase")),
        new(AtoDoProcessoErrorCodes.ConvocacaoDeclaradaMaisDeUmaVez, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.convocacao_declarada_mais_de_uma_vez", "O edital prevê mais de um ato de convocação na fase")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaPublicacaoDoItemDoEdital() =>
    [
        // Publicação de item do edital e correção de resultado (UNI-REQ-0157, UNI-REQ-0158, UNI-REQ-0162, UNI-REQ-0163).
        new(AtoDoProcessoErrorCodes.ProdutoNaoDeclarado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.ato_do_processo.produto_nao_declarado", "Publicação prevista não encontrada")),
        new(AtoDoProcessoErrorCodes.ProdutoJaPublicado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.produto_ja_publicado", "O item do edital já foi publicado neste ciclo; a correção é errata ou retificação do ato")),
        new(AtoDoProcessoErrorCodes.PreliminarNaoPublicado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.preliminar_nao_publicado", "O resultado definitivo só sai depois do preliminar do ciclo vigente da mesma matéria")),
        new(AtoDoProcessoErrorCodes.PrazoDeRecursoNaoRegistrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.prazo_de_recurso_nao_registrado", "O prazo de recurso contra o resultado preliminar não foi registrado")),
        new(AtoDoProcessoErrorCodes.PrazoDeRecursoAberto, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.prazo_de_recurso_aberto", "O prazo de recurso contra o resultado preliminar ainda não terminou")),
        new(AtoDoProcessoErrorCodes.RecursosSemJulgamento, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.recursos_sem_julgamento", "Há recurso contra o resultado preliminar sem julgamento")),
        new(AtoDoProcessoErrorCodes.ChamadaNaoIndicada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.chamada_nao_indicada", "O resultado precisa indicar a chamada a que se refere")),
        new(AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.politica_de_divulgacao_nao_confirmada", "A publicação de resultado exige a confirmação da política de divulgação do certame")),
        new(AtoDoProcessoErrorCodes.UsuarioNaoIdentificado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.usuario_nao_identificado", "O token não identifica quem confirma a política de divulgação")),
        new(AtoDoProcessoErrorCodes.AtoCorrigidoNaoEhDoProduto, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.ato_corrigido_nao_eh_do_produto", "O ato corrigido não é uma publicação do item informado")),
        new(AtoDoProcessoErrorCodes.PreliminarFechadoPeloDefinitivo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.preliminar_fechado_pelo_definitivo", "O resultado preliminar não se corrige depois do definitivo; corrija o definitivo")),
        new(AtoDoProcessoErrorCodes.AtoCorrigidoEhItemDoEdital, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.ato_do_processo.ato_corrigido_eh_item_do_edital", "O ato corrigido é um item do edital e só se corrige pela publicação do item")),
    ];
}
