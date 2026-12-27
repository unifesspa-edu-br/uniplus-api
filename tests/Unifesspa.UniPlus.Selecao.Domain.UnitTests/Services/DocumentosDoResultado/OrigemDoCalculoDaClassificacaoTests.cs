namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

public sealed class OrigemDoCalculoDaClassificacaoTests
{
    private readonly CenarioDoDocumentoDaClassificacao _cenario = new();

    [Fact(DisplayName = "O pedido trava o cálculo da classificação e o fim da geração trava só contra um cálculo novo")]
    public async Task Travar_CadaMomento_UsaATravaDele()
    {
        IOrigemDoDocumento origem = _cenario.Origem();

        await origem.TravarPedidoAsync(ApoioDoCalculoDaClassificacao.Processo, CancellationToken.None);
        await origem.TravarFimAsync(ApoioDoCalculoDaClassificacao.Processo, CancellationToken.None);

        Received.InOrder(() =>
        {
            _ = _cenario.Processos.TravarParaCalcularAClassificacaoAsync(ApoioDoCalculoDaClassificacao.Processo, CancellationToken.None);
            _ = _cenario.Processos.TravarParaMudarAInscricaoAsync(ApoioDoCalculoDaClassificacao.Processo, CancellationToken.None);
        });
    }

    [Fact(DisplayName = "O documento continua atual enquanto o cálculo dele é o último do item")]
    public async Task ContinuaAtual_CalculoNovo_DeixaDeValer()
    {
        DocumentoDoResultado documento = await DocumentoAsync();
        IOrigemDoDocumento origem = _cenario.Origem();

        (await origem.ContinuaAtualAsync(documento, CancellationToken.None)).Should().BeTrue();
        _cenario.Publicacao.ComUltimo(_cenario.Publicacao.Ultimo with { Id = Guid.CreateVersion7() });
        (await origem.ContinuaAtualAsync(documento, CancellationToken.None)).Should().BeFalse();
    }

    [Fact(DisplayName = "A leitura do documento dá o mesmo resumo do pedido enquanto os dados não mudam")]
    public async Task Ler_MesmosDados_MesmoResumo()
    {
        PedidoConferido pedido = await _cenario.ConferidoAsync();
        DocumentoDoResultado documento = await DocumentoAsync();
        IOrigemDoDocumento origem = _cenario.Origem();

        Result<DadosDaOrigem> dados = await origem.LerAsync(documento, CancellationToken.None);

        dados.Value!.ResumoSemAssinantes.Should().Be(pedido.ResumoSemAssinantes);
        dados.Value.Nomes.Should().HaveCount(3);
    }

    [Fact(DisplayName = "O pedido sem recusa grava o documento em geração e manda gerá-lo")]
    public async Task Pedir_SemRecusa_GravaEPedeAGeracao()
    {
        (Result<Guid> resposta, object[] mensagens) = await _cenario.PedirAsync();

        _cenario.Documentos.Received(1).Adicionar(Arg.Is<DocumentoDoResultado>(
            documento => documento.Id == resposta.Value && documento.PedidoPorConta == CenarioDoDocumentoDaClassificacao.Conta));
        mensagens.Should().Equal(new GerarDocumentoDoResultado(resposta.Value));
    }

    [Fact(DisplayName = "O pedido recusado devolve todas as recusas, sem travar, gravar nem mandar gerar")]
    public async Task Pedir_ComRecusas_NaoGravaNada()
    {
        _cenario.SemPareceres();
        _cenario.SemListaDeAssinantes();

        (Result<Guid> resposta, object[] mensagens) = await _cenario.PedirAsync();

        resposta.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            PublicacaoDoResultadoErrorCodes.InscricoesSemParecer, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes.AssinantesErrorCodes.EmissaoSemAssinantes);
        mensagens.Should().BeEmpty();
        _cenario.Documentos.DidNotReceiveWithAnyArgs().Adicionar(default!);
        await _cenario.Processos.DidNotReceiveWithAnyArgs().TravarParaCalcularAClassificacaoAsync(default, default);
    }

    private async Task<DocumentoDoResultado> DocumentoAsync()
    {
        PedidoConferido pedido = await _cenario.ConferidoAsync();
        return DocumentoDoResultado.Pedir(pedido.Item, pedido.Origem, pedido.VersaoConfiguracaoId, pedido.ResumoSemAssinantes,
            new("conta-ficticia", "Servidora de Teste", CenarioDoCalculoNaPublicacao.Encerradas),
            CenarioDoCalculoNaPublicacao.Encerradas.AddHours(1), CadastroDeAssinantesDeTeste.AsDuasAptas());
    }
}
