namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EnvioDeDocumentoDeFasePosteriorTests
{
    [Fact]
    public async Task ExigenciaDeFasePosterior_LeituraEInicioRecusamEnvio()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = cenario.Rascunho();
        DocumentosEnviadosDaInscricao leitura = new(cenario.Documentos, cenario.Correcoes, cenario.ResolverPermissao());
        ArquivosDaInscricao arquivos = await leitura.CarregarParaOCandidatoAsync(inscricao, null, DivulgacaoDeTeste.DentroDoPeriodo, CancellationToken.None);
        arquivos.Permissao.RecusaDaAlteracao(cenario.DeOutraFase.FormularioCodigo.Valor).Should().BeNull();
        DocumentoDaInscricaoDto documento = await Projetar(cenario, arquivos);
        documento.Acoes.PodeEnviarArquivo.Should().BeFalse();
        (await cenario.Iniciar(cenario.DeOutraFase)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
    }

    private static async Task<DocumentoDaInscricaoDto> Projetar(CenarioDosDocumentosDaInscricaoDeTeste cenario, ArquivosDaInscricao arquivos)
    {
        ResultadoDaAvaliacaoDaInscricao avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with
        {
            Documentos = new DocumentosDaInscricao([new(cenario.DeOutraFase, SituacaoDoDocumento.Pendente, null, null, [], null)],
                new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), []),
        };
        AvaliacaoDaInscricaoDto resposta = AvaliacaoDaInscricaoDto.De(avaliacao, cenario.Configuracao.Cronograma.CronogramaFases,
            arquivos.ParaOCandidato(), await cenario.ContextoAsync(), Substitute.For<IEnderecoNoAcervoPublico>(), arquivos.Permissao);
        return resposta.Documentos.Fases.SelectMany(f => f.Documentos).Single();
    }
}
