namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ErrosDaSessaoDaBancaTests
{
    private static readonly IDomainErrorMapper Mapper = MapperDoModuloDeTeste.Criar();

    [Theory]
    [InlineData(SessaoDaBancaErrorCodes.NaoEncontrada, 404, "uniplus.selecao.sessao_da_banca.nao_encontrada", "Sessão não encontrada")]
    [InlineData(SessaoDaBancaErrorCodes.PrecondicaoRequerida, 428, "uniplus.selecao.sessao_da_banca.precondicao_requerida", "Não foi possível conferir se a sessão está atualizada")]
    [InlineData(SessaoDaBancaErrorCodes.PrecondicaoFalhou, 412, "uniplus.selecao.sessao_da_banca.precondicao_falhou", "A sessão foi alterada depois que você a abriu")]
    [InlineData(SessaoDaBancaErrorCodes.JaIniciada, 409, "uniplus.selecao.sessao_da_banca.ja_iniciada", "A sessão já começou ou já terminou")]
    [InlineData(SessaoDaBancaErrorCodes.SemAlteracao, 422, "uniplus.selecao.sessao_da_banca.sem_alteracao", "Nenhum dado da sessão mudou")]
    [InlineData(SessaoDaBancaErrorCodes.PeriodoInvalido, 422, "uniplus.selecao.sessao_da_banca.periodo_invalido", "Data ou horário da sessão inválido")]
    [InlineData(SessaoDaBancaErrorCodes.AntesDoDiaPermitido, 422, "uniplus.selecao.sessao_da_banca.antes_do_dia_permitido", "Sessão antes do dia permitido")]
    [InlineData(SessaoDaBancaErrorCodes.BancaIncompletaNoHorario, 422, "uniplus.selecao.sessao_da_banca.banca_incompleta_no_horario", "Banca incompleta no horário")]
    [InlineData(SessaoDaBancaErrorCodes.FormaNaoDeclarada, 422, "uniplus.selecao.sessao_da_banca.forma_nao_declarada", "A banca não declara a forma da sessão")]
    [InlineData(SessaoDaBancaErrorCodes.AcessoInvalido, 422, "uniplus.selecao.sessao_da_banca.acesso_invalido", "Local ou link da sala inválido")]
    [InlineData(SessaoDaBancaErrorCodes.LinksDaMesmaSala, 422, "uniplus.selecao.sessao_da_banca.links_da_mesma_sala", "Os dois links levam à mesma sala")]
    [InlineData(SessaoDaBancaErrorCodes.ParticipanteForaDaChamada, 422, "uniplus.selecao.sessao_da_banca.participante_fora_da_chamada", "Pessoa de outra banca ou de outra chamada")]
    [InlineData(SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas, 422, "uniplus.selecao.sessao_da_banca.videoconferencia_com_varias_pessoas", "Videoconferência com mais de uma pessoa")]
    [InlineData(SessaoDaBancaErrorCodes.ParticipacaoMudou, 409, "uniplus.selecao.sessao_da_banca.participacao_mudou", "A participação da pessoa mudou")]
    [InlineData(SessaoDaBancaErrorCodes.ParticipanteIndisponivel, 422, "uniplus.selecao.sessao_da_banca.participante_indisponivel", "A pessoa não pode mudar de sessão agora")]
    [InlineData(SessaoDaBancaErrorCodes.AindaNaoComecou, 409, "uniplus.selecao.sessao_da_banca.ainda_nao_comecou", "A sessão ainda não começou")]
    [InlineData(SessaoDaBancaErrorCodes.AlteradaPorOutraPessoa, 409, "uniplus.selecao.sessao_da_banca.alterada_por_outra_pessoa", "Uma das sessões foi alterada depois que você abriu a lista")]
    [InlineData(SessaoDaBancaErrorCodes.FaltaAntesDaTolerancia, 409, "uniplus.selecao.sessao_da_banca.falta_antes_da_tolerancia", "A tolerância de atraso ainda não terminou")]
    [InlineData(SessaoDaBancaErrorCodes.MotivoDaFaltaInvalido, 422, "uniplus.selecao.sessao_da_banca.motivo_da_falta_invalido", "Motivo da falta inválido")]
    [InlineData(SessaoDaBancaErrorCodes.PresencaSemAlteracao, 422, "uniplus.selecao.sessao_da_banca.presenca_sem_alteracao", "O registro da pessoa não mudou")]
    [InlineData(SessaoDaBancaErrorCodes.RemarcacaoImpedida, 409, "uniplus.selecao.sessao_da_banca.remarcacao_impedida", "A pessoa não pode ser remarcada")]
    [InlineData(SessaoDaBancaErrorCodes.MotivoDaRemarcacaoInvalido, 422, "uniplus.selecao.sessao_da_banca.motivo_da_remarcacao_invalido", "Motivo da remarcação inválido")]
    public void Resolver_RecusaDaAgendaDasBancas_DevolveOContrato(string codigo, int status, string codigoPublico, string titulo)
    {
        (int Status, string Type, string Title, string Code, bool RetryableConflict) resultado =
            DomainErrorProblemDetailsFactory.Resolve(new DomainError(codigo, "detalhe"), Mapper);

        resultado.Status.Should().Be(status);
        resultado.Code.Should().Be(codigoPublico);
        resultado.Type.Should().Be(MapperDoModuloDeTeste.BaseUriDeErros + codigoPublico);
        resultado.Title.Should().Be(titulo);
        resultado.RetryableConflict.Should().BeFalse();
    }
}
