namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Recusas da conferência de endereço no Geo e da importação das notas do ENEM.
/// </summary>
internal static class ErrosDasIntegracoesExternas
{
    internal const string TituloGeoIndisponivel = "Não foi possível conferir os municípios e endereços agora";

    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        // Conferência do endereço do candidato no Geo (ADR-0136).
        new(ConferenciaEnderecoGeoErrorCodes.CepNaoResolve, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.conferencia_endereco_geo.cep_nao_resolve", "O CEP informado não tem cobertura no Geo")),
        new(ConferenciaEnderecoGeoErrorCodes.CidadeDivergente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.conferencia_endereco_geo.cidade_divergente", "O CEP informado resolve para uma cidade diferente da declarada")),
        new(ConferenciaEnderecoGeoErrorCodes.MunicipioNaoEncontrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.conferencia_endereco_geo.municipio_nao_encontrado", "O município informado não existe no Geo")),
        new(ConferenciaEnderecoGeoErrorCodes.MunicipioDivergente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.conferencia_endereco_geo.municipio_divergente", "O município informado não pertence à UF declarada")),
        // Falha fechada: o Geo não respondeu — temporário, nunca "aceito".
        new(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel, new DomainErrorMapping(StatusCodes.Status503ServiceUnavailable, "uniplus.selecao.conferencia_endereco_geo.geo_indisponivel", TituloGeoIndisponivel)),
        new(FiltroDeTipoDosLeiautesDoInep.CodigoDeErro, new DomainErrorMapping(StatusCodes.Status400BadRequest, "uniplus.selecao.leiaute_do_inep.filtro_de_tipo_invalido", "Tipo do filtro de leiautes do INEP inválido")),
        .. ErrosDasNotasDoEnem(),
        .. ErrosDosEnviosAoInep(),
        .. ErrosDosConflitosDoInep(),
        new(NotasDoEnemErrorCodes.OfertaDeInscricaoForaDoEdital, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.oferta_de_inscricao_fora_do_edital", "Há inscrição que concorre a um curso que não está no edital divulgado")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> ErrosDosConflitosDoInep() =>
    [
        new(NotasDoEnemErrorCodes.ConflitoDeImportacaoQueNaoVale, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.conflito_de_importacao_que_nao_vale", "O conflito pertence a uma importação que já não vale para esta inscrição; consulte o conflito da importação vigente.")),
        new(NotasDoEnemErrorCodes.EscolhaRepetida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.escolha_repetida", "Esta mesma linha, com esta mesma justificativa, já é a decisão vigente deste curso.")),
        new(NotasDoEnemErrorCodes.JustificativaDaEscolhaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.justificativa_da_escolha_invalida", $"A justificativa da escolha é obrigatória e deve ter no máximo {TextoSensivel.TamanhoMaximoEmCaracteres} caracteres.")),
        new(NotasDoEnemErrorCodes.LinhaEliminadaNoCurso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.linha_eliminada_no_curso", "A linha informada está eliminada neste curso e não concorre nele.")),
        new(NotasDoEnemErrorCodes.LinhaForaDoConflito, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.linha_fora_do_conflito", "A linha informada não é uma das linhas deste conflito avaliadas neste curso.")),
        new(NotasDoEnemErrorCodes.ConflitoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.notas_do_enem.conflito_nao_encontrado", "O conflito não foi encontrado")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> ErrosDosEnviosAoInep() =>
    [
        new(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.notas_do_enem.envio_ao_inep_nao_encontrado", "O envio ao INEP não foi encontrado")),
        new(NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.parte_do_envio_nao_informada", "Informe o envio e a parte a que o arquivo responde")),
        new(NotasDoEnemErrorCodes.ArquivoForaDoLeiaute, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.arquivo_fora_do_leiaute", "O arquivo não confere com o leiaute escolhido")),
        new(NotasDoEnemErrorCodes.RetornoNaoCorrespondeAParte, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.retorno_nao_corresponde_a_parte", "O arquivo não corresponde à parte informada")),
        new(NotasDoEnemErrorCodes.RetornoDeEnvioSuperado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.retorno_de_envio_superado", "O envio informado foi substituído por um envio mais recente")),
        new(NotasDoEnemErrorCodes.ArquivoDepoisDaPublicacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.arquivo_depois_da_publicacao", "O resultado preliminar já foi publicado")),
        new(NotasDoEnemErrorCodes.EscolhaDaLinhaDepoisDaPublicacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.escolha_da_linha_depois_da_publicacao", "A escolha da linha não pode mais mudar")),
        new(NotasDoEnemErrorCodes.ParteDoEnvioNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.notas_do_enem.parte_do_envio_nao_encontrada", "A parte do envio não foi encontrada")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> ErrosDasNotasDoEnem() =>
    [
        // Envio ao INEP e importação das notas do ENEM (ADR-0148 e ADR-0149).
        new(NotasDoEnemErrorCodes.EtapaNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.notas_do_enem.etapa_nao_encontrada", "A etapa não pertence ao processo seletivo")),
        new(NotasDoEnemErrorCodes.EtapaSemNotaDoEnem, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.etapa_sem_nota_do_enem", "A etapa não tem a nota vinda do ENEM")),
        new(NotasDoEnemErrorCodes.EdicaoNaoAdmitida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.edicao_nao_admitida", "A edição do exame não está entre as edições previstas para a etapa")),
        new(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.fora_do_periodo_da_fase", "A fase da banca de importação das notas do ENEM está fora do período publicado")),
        new(NotasDoEnemErrorCodes.LeiauteIndisponivel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.leiaute_indisponivel", "O leiaute escolhido não está disponível")),
        new(NotasDoEnemErrorCodes.EdicaoSemInscritos, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.edicao_sem_inscritos", "Nenhuma inscrição enviada escolheu esta edição")),
        new(NotasDoEnemErrorCodes.ArquivoVazio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.arquivo_vazio", "O arquivo não foi enviado ou está vazio")),
        new(NotasDoEnemErrorCodes.ArquivoGrandeDemais, new DomainErrorMapping(StatusCodes.Status413PayloadTooLarge, "uniplus.selecao.notas_do_enem.arquivo_grande_demais", "O arquivo passa do tamanho aceito")),
        new(NotasDoEnemErrorCodes.TipoDeArquivoNaoAceito, new DomainErrorMapping(StatusCodes.Status415UnsupportedMediaType, "uniplus.selecao.notas_do_enem.tipo_de_arquivo_nao_aceito", "O tipo do arquivo não é aceito")),
        new(NotasDoEnemErrorCodes.LoteNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.notas_do_enem.lote_nao_encontrado", "O lote de notas não foi encontrado")),
        new(NotasDoEnemErrorCodes.CodigoDeSituacaoDesconhecido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.codigo_de_situacao_desconhecido", "O arquivo traz um código de situação que o leiaute não conhece")),
        new(NotasDoEnemErrorCodes.InscricoesEmAndamento, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.notas_do_enem.inscricoes_em_andamento", "As inscrições do processo ainda não terminaram")),
    ];
}
