namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class ErrosDaAvaliacaoDaConvocacaoTests
{
    private static readonly IDomainErrorMapper Mapper = MapperDoModuloDeTeste.Criar();

    [Theory]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada, 404, "uniplus.selecao.avaliacao.nao_encontrada", "Cadastro não encontrado")]
    [InlineData(BancaErrorCodes.NaoPermiteAssumir, 422, "uniplus.selecao.banca.nao_permite_assumir", "A banca não permite assumir cadastros")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida, 409, "uniplus.selecao.avaliacao.ja_atribuida", "Cadastro já atribuído")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.SemEnvio, 409, "uniplus.selecao.avaliacao.sem_envio", "O convocado não enviou os documentos")]
    [InlineData(PreAnaliseErrorCodes.PrazoEncerrado, 422, "uniplus.selecao.pre_analise.prazo_encerrado", "Prazo de envio encerrado")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido, 422, "uniplus.selecao.avaliacao.limite_atingido", "Limite de cadastros atingido")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.NenhumaInformada, 422, "uniplus.selecao.avaliacao.nenhuma_informada", "Nenhum cadastro informado")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.QuantidadeAcimaDoLimite, 422, "uniplus.selecao.avaliacao.quantidade_acima_do_limite", "Cadastros demais no pedido")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.Repetida, 422, "uniplus.selecao.avaliacao.repetida", "Cadastro repetido")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida, 422, "uniplus.selecao.avaliacao.justificativa_invalida", "Justificativa inválida")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.DestinoIndisponivel, 422, "uniplus.selecao.avaliacao.destino_indisponivel", "Pessoa escolhida indisponível")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento, 409, "uniplus.selecao.avaliacao.envio_em_andamento", "O período de envio ainda não terminou")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.AtribuicaoMudou, 409, "uniplus.selecao.avaliacao.atribuicao_mudou", "A atribuição do cadastro mudou")]
    [InlineData(FiltroPedidoDeCadastros.SituacaoInvalida, 400, "uniplus.selecao.avaliacao.filtro_de_situacao_invalido", "Situação do filtro inválida")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.TermoDaBuscaInvalido, 422, "uniplus.selecao.avaliacao.termo_da_busca_invalido", "Texto da busca inválido")]
    [InlineData(FiltroPedidoDeCadastros.SituacaoDaBuscaInvalida, 422, "uniplus.selecao.avaliacao.situacao_da_busca_invalida", "Situação da busca inválida")]
    public void Resolver_RecusaDosCadastrosDaBanca_DevolveOContrato(string codigo, int status, string codigoPublico, string titulo)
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
