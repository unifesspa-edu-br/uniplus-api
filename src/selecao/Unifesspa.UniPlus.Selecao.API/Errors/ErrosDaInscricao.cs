namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Recusas da inscrição do candidato.
/// </summary>
internal static class ErrosDaInscricao
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        .. IdentidadeDoTokenEDonoDaInscricao(),
        .. CicloDeVidaDaInscricao(),
        .. CondicoesDoProcessoParaReceberInscricao(),
        .. ConcorrenciaNaGravacaoDaInscricao(),
        .. InscricaoOuPartesNaoEncontradas(),
        .. RespostasAoFormulario(),
        .. AceiteDeTermos(),
        .. DadosPessoaisDoTitular(),
        .. EnderecoDoCandidato(),
        .. OfertaESegundaOpcaoDeCurso(),
        .. CondicoesParaSubmeterAInscricao(),
        .. ComprovanteDaInscricao(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> IdentidadeDoTokenEDonoDaInscricao() =>
    [
        new(InscricaoErrorCodes.ContaIdObrigatorio, new DomainErrorMapping(StatusCodes.Status403Forbidden, "uniplus.selecao.inscricao.conta_id_obrigatorio", "O token precisa trazer o claim sub")),
        new(InscricaoErrorCodes.EmissorObrigatorio, new DomainErrorMapping(StatusCodes.Status403Forbidden, "uniplus.selecao.inscricao.emissor_obrigatorio", "O token precisa trazer o emissor")),
        new(InscricaoErrorCodes.DonoDivergente, new DomainErrorMapping(StatusCodes.Status403Forbidden, "uniplus.selecao.inscricao.dono_divergente", "Esta inscrição pertence a outro candidato")),
        new("Inscricao.CpfAusenteNoToken", new DomainErrorMapping(StatusCodes.Status403Forbidden, "uniplus.selecao.inscricao.cpf_ausente_no_token", "O token precisa trazer o claim cpf")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> CicloDeVidaDaInscricao() =>
    [
        new(InscricaoErrorCodes.DescarteSoDeRascunho, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.descarte_so_de_rascunho", "Só o rascunho da inscrição pode ser descartado")),
        new(InscricaoErrorCodes.CancelamentoSoDeEnviada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.cancelamento_so_de_enviada", "Só a inscrição enviada pode ser cancelada")),
        new(InscricaoErrorCodes.InscricaoCancelada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.inscricao_cancelada", "A inscrição cancelada não pode mais ser alterada")),
        new(InscricaoErrorCodes.MotivoDoCancelamentoLongo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.motivo_do_cancelamento_longo", "O motivo do cancelamento excede o tamanho máximo")),
        new(InscricaoErrorCodes.RascunhoSoAntesDoEnvio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.rascunho_so_antes_do_envio", "A inscrição enviada só muda por novo envio")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> CondicoesDoProcessoParaReceberInscricao() =>
    [
        new(InscricaoErrorCodes.CorrecaoPendenteNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.inscricao.correcao_pendente_nao_encontrada", "Correção pendente não encontrada")),
        new(InscricaoErrorCodes.ForaDoPeriodo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.fora_do_periodo", "A inscrição está fora do período de inscrição")),
        new(InscricaoErrorCodes.ProcessoSemInscricao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.processo_sem_inscricao", "Este processo seletivo não recebe inscrição pelo sistema")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> ConcorrenciaNaGravacaoDaInscricao() =>
    [
        new(InscricaoErrorCodes.PrecondicaoRequerida, new DomainErrorMapping(StatusCodes.Status428PreconditionRequired, "uniplus.selecao.inscricao.precondicao_requerida", "Não foi possível conferir se a inscrição está atualizada")),
        new(InscricaoErrorCodes.PrecondicaoFalhou, new DomainErrorMapping(StatusCodes.Status412PreconditionFailed, "uniplus.selecao.inscricao.precondicao_falhou", "A inscrição foi alterada depois que você a abriu")),
        new("Inscricao.CorridaInconsistente", new DomainErrorMapping(StatusCodes.Status500InternalServerError, "uniplus.selecao.inscricao.corrida_inconsistente", "A inscrição colidiu no índice único, mas não foi possível relê-la")),
        new(InscricaoErrorCodes.ConflitoDeConcorrencia, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.inscricao.conflito_de_concorrencia", "Esta inscrição foi alterada por outra operação", RetryableConflict: true)),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> InscricaoOuPartesNaoEncontradas() =>
    [
        new(InscricaoErrorCodes.NaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.inscricao.nao_encontrada", "Inscrição não encontrada neste processo seletivo")),
        new(InscricaoErrorCodes.CampoNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.inscricao.campo_nao_encontrado", "Campo da inscrição não encontrado")),
        new(InscricaoErrorCodes.FaseNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.inscricao.fase_nao_encontrada", "A fase pedida não está no cronograma da versão da inscrição")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> RespostasAoFormulario() =>
    [
        new(InscricaoErrorCodes.RespostaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.resposta_invalida", "A resposta não atende a uma restrição do formulário")),
        new(InscricaoErrorCodes.DataForaDaFaixa, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.data_fora_da_faixa", "A data informada fica fora dos limites que o campo admite")),
        new(InscricaoErrorCodes.EnderecoForaDoGmail, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.endereco_fora_do_gmail", "O endereço informado não é do Gmail")),
        new(InscricaoErrorCodes.DadoForaDoFormulario, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.dado_fora_do_formulario", "A resposta é de um campo que o formulário não coleta")),
        new(InscricaoErrorCodes.GrupoForaDoFormulario, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.grupo_fora_do_formulario", "A resposta é de um grupo que o formulário não coleta")),
        new(InscricaoErrorCodes.DadoForaDoGrupo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.dado_fora_do_grupo", "A resposta da ocorrência é de um campo que não pertence ao grupo")),
        new(InscricaoErrorCodes.DadoSoDeGrupo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.dado_so_de_grupo", "A resposta é de um campo que só existe dentro de um grupo")),
        new(InscricaoErrorCodes.GrupoMalFormado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.grupo_mal_formado", "O grupo veio sem a lista de ocorrências ou com uma ocorrência nula")),
        new(InscricaoErrorCodes.ValorForaDoTipo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.valor_fora_do_tipo", "A resposta não tem o tipo que o campo pede")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> AceiteDeTermos() =>
    [
        new(InscricaoErrorCodes.AceiteMalFormado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.aceite_mal_formado", "O aceite veio nulo ou sem o código do termo ou o hash da versão")),
        new(InscricaoErrorCodes.AceiteRepetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.aceite_repetido", "O mesmo termo foi aceito mais de uma vez")),
        new(InscricaoErrorCodes.AceiteForaDoFormulario, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.aceite_fora_do_formulario", "O aceite é de um termo que o formulário não exige")),
        new(InscricaoErrorCodes.AceiteDeOutraVersao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.aceite_de_outra_versao", "O aceite não é da versão do termo que o formulário apresenta")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DadosPessoaisDoTitular() =>
    [
        new(InscricaoErrorCodes.CpfDiferenteDoDono, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.cpf_diferente_do_dono", "O CPF informado não é o do titular da conta")),
        new(InscricaoErrorCodes.CpfNaoPodeSerRemovido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.cpf_nao_pode_ser_removido", "O CPF da inscrição não pode ser removido")),
        new(InscricaoErrorCodes.NomeDiferenteDoLogin, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.nome_diferente_do_login", "O nome informado não é o da conta do candidato")),
        new(InscricaoErrorCodes.NomeAusenteNoLogin, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.nome_ausente_no_login", "O login não traz o nome completo do candidato")),
        new(InscricaoErrorCodes.NomeSocialDiferenteDaConta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.nome_social_diferente_da_conta", "O nome social informado não é o da conta do candidato")),
        new(InscricaoErrorCodes.NomeSocialAusenteNaConta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.nome_social_ausente_na_conta", "A conta do candidato não tem nome social cadastrado")),
        new(InscricaoErrorCodes.NomeSocialComUmaSoPalavra, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.nome_social_com_uma_so_palavra", "O nome social tem uma só palavra")),
        new(InscricaoErrorCodes.NomeSocialIgualAoNomeCivil, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.nome_social_igual_ao_nome_civil", "O nome social é igual ao nome civil")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> EnderecoDoCandidato() =>
    [
        new(InscricaoErrorCodes.EnderecoSemCep, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.endereco_sem_cep", "O endereço só é aceito com CEP")),
        new(InscricaoErrorCodes.EnderecoComplementoLongo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.endereco_complemento_longo", "O complemento do endereço passa de 300 caracteres")),
        new(InscricaoErrorCodes.EnderecoCepNaoEncontrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.endereco_cep_nao_encontrado", "O CEP informado não foi encontrado")),
        new(InscricaoErrorCodes.EnderecoCepDeOutraCidade, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.endereco_cep_de_outra_cidade", "O CEP informado pertence a outra cidade que a declarada")),
        new(InscricaoErrorCodes.EnderecoCepNaoConfirmado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.endereco_cep_nao_confirmado", "O CEP só resolvido por faixa precisa da confirmação do candidato")),
        new(InscricaoErrorCodes.EnderecoLogradouroObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.endereco_logradouro_obrigatorio", "O logradouro é obrigatório no envio da inscrição")),
        new(InscricaoErrorCodes.EnderecoBairroObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.endereco_bairro_obrigatorio", "O bairro é obrigatório no envio da inscrição")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> OfertaESegundaOpcaoDeCurso() =>
    [
        new(InscricaoErrorCodes.OfertaForaDoProcesso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.oferta_fora_do_processo", "A oferta de curso escolhida não é deste processo seletivo")),
        new(InscricaoErrorCodes.OfertaObrigatoria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.oferta_obrigatoria", "A inscrição precisa de uma oferta de curso")),
        new(InscricaoErrorCodes.SegundaOpcaoNaoAdmitida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.segunda_opcao_nao_admitida", "A versão do processo em que a inscrição foi aberta admite uma só opção de curso")),
        new(InscricaoErrorCodes.SegundaOpcaoIgualAPrimeira, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.segunda_opcao_igual_a_primeira", "A 2ª opção de curso é a mesma da 1ª")),
        new(InscricaoErrorCodes.SegundaOpcaoSemPrimeira, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.segunda_opcao_sem_primeira", "A 2ª opção de curso só existe com a 1ª opção")),
        new(InscricaoErrorCodes.ListaDeEsperaObrigatoria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.lista_de_espera_obrigatoria", "A inscrição precisa da escolha do curso da lista de espera")),
        new(InscricaoErrorCodes.ListaDeEsperaNaoPrevista, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.lista_de_espera_nao_prevista", "O edital não pede a indicação do curso da lista de espera")),
        new(InscricaoErrorCodes.ListaDeEsperaForaDasOpcoes, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.lista_de_espera_fora_das_opcoes", "O curso da lista de espera não está entre as opções escolhidas")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> CondicoesParaSubmeterAInscricao() =>
    [
        new(InscricaoErrorCodes.ItemObrigatorioAusente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.item_obrigatorio_ausente", "Um item visível e obrigatório está sem resposta")),
        new(InscricaoErrorCodes.Impedimento, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.impedimento", "Uma resposta impede o envio desta inscrição")),
        new(InscricaoErrorCodes.GrupoContagemInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.grupo_contagem_invalida", "O número de ocorrências do grupo não respeita o mínimo ou o máximo exigido")),
        new(InscricaoErrorCodes.GrupoCandidatoAusente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.grupo_candidato_ausente", "O grupo inclui o candidato, mas nenhuma ocorrência o representa")),
        new(InscricaoErrorCodes.GrupoIdDuplicado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.grupo_id_duplicado", "Duas ocorrências do grupo repetem o mesmo id")),
        new(InscricaoErrorCodes.TermoNaoAceito, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.termo_nao_aceito", "Um termo obrigatório não foi aceito na versão da inscrição")),
        new(InscricaoErrorCodes.NenhumaModalidade, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.nenhuma_modalidade", "As respostas não dão nenhuma das modalidades ofertadas")),
        new(InscricaoErrorCodes.DocumentoObrigatorioAusente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.documento_obrigatorio_ausente", "Falta enviar um documento obrigatório")),
        new(InscricaoErrorCodes.DocumentoObrigatorioEmVerificacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.documento_obrigatorio_em_verificacao", "Há documento obrigatório com o arquivo ainda em verificação")),
        new(InscricaoErrorCodes.ModalidadeNaoDecidida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.modalidade_nao_decidida", "As respostas ainda não decidem as modalidades em que o candidato concorre")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> ComprovanteDaInscricao() =>
    [
        new(InscricaoErrorCodes.ComprovanteDeInscricaoCancelada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.comprovante_de_inscricao_cancelada", "A inscrição cancelada não tem comprovante para exibir nem imprimir")),
        new(InscricaoErrorCodes.ComprovanteNaoEncontrado, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.inscricao.comprovante_nao_encontrado", "A inscrição não tem o comprovante com este número")),
    ];
}
