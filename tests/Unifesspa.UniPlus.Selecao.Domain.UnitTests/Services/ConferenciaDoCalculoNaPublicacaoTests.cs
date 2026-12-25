namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

public sealed class ConferenciaDoCalculoNaPublicacaoTests
{
    private readonly CenarioDoCalculoNaPublicacao _cenario = new();

    [Theory(DisplayName = "Com o cálculo concluído e atualizado, a publicação leva o último cálculo do próprio item")]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo)]
    public async Task ConferirAsync_CalculoEmOrdem_LevaOCalculo(PapelDaPublicacaoPrevista papel)
    {
        _cenario.Fase = FaseDoResultado(papel, TipoMotivoDeDecisao.Classificacao);
        _cenario.ComUltimo(Registrar(Concluida(), numero: 3));

        CalculoNaPublicacaoConferido resultado = await ConferirAsync();

        resultado.Recusas.Should().BeEmpty();
        resultado.Calculo.Should().Be(new CalculoAPublicar(_cenario.Ultimo.Id, _cenario.Item));
    }

    [Fact(DisplayName = "Sem cálculo registrado, a publicação é recusada")]
    public async Task ConferirAsync_SemCalculo_Recusa()
    {
        _cenario.SemCalculo();

        await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoAusente);
    }

    [Fact(DisplayName = "O cálculo anterior à retificação do edital é recusado, e a mensagem diz a causa")]
    public async Task ConferirAsync_EditalRetificado_Recusa()
    {
        _cenario.ComUltimo(_cenario.Ultimo with { VersaoConfiguracaoId = Guid.CreateVersion7() });

        CalculoNaPublicacaoConferido resultado = await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);

        resultado.Recusas[0].Error.Message.Should().Contain("O edital foi retificado depois do cálculo.");
    }

    [Fact(DisplayName = "O cálculo feito com outros dados é recusado")]
    public async Task ConferirAsync_DadosAlterados_Recusa()
    {
        _cenario.ComUltimo(_cenario.Ultimo with { ResumoDasEntradas = new string('f', 64) });

        await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);
    }

    [Fact(DisplayName = "Quando há pendência para calcular de novo, a recusa também diz qual é")]
    public async Task ConferirAsync_DadosComPendencia_InformaAsCausas()
    {
        _cenario.Instante = CenarioDoCalculoNaPublicacao.EmAndamento;

        CalculoNaPublicacaoConferido resultado = await ConferirAsync();

        Codigos(resultado).Should().HaveCountGreaterThan(1).And.StartWith(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);
        resultado.Calculo.Should().BeNull();
    }

    [Fact(DisplayName = "Sem a confirmação do fim da importação das notas que vale, a publicação é recusada, e a causa vem junto")]
    public async Task ConferirAsync_SemConfirmacaoDaImportacao_Recusa()
    {
        _cenario.ImportacaoConfirmada = false;

        await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado,
            CalculoDaClassificacaoErrorCodes.ImportacaoDasNotasNaoConfirmada);
    }

    [Fact(DisplayName = "O cálculo que parou num empate não pode ser publicado")]
    public async Task ConferirAsync_CalculoParadoNumEmpate_Recusa()
    {
        _cenario.ComUltimo(Registrar(Interrompida()));

        await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim);
    }

    [Fact(DisplayName = "O cálculo desatualizado que parou num empate é recusado só por estar desatualizado")]
    public async Task ConferirAsync_DesatualizadoEParado_RecusaPorEstarDesatualizado()
    {
        _cenario.ComUltimo(Registrar(Interrompida()));
        _cenario.ComUltimo(_cenario.Ultimo with { VersaoConfiguracaoId = Guid.CreateVersion7() });

        await ExigirRecusasAsync(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);
    }

    [Fact(DisplayName = "O fuso que não se resolve impede a publicação, e a causa é a dele")]
    public async Task ConferirAsync_ComparacaoFalha_Recusa()
    {
        _cenario.ComFuso(Result<TimeZoneInfo>.Failure(new("uniplus.teste.fuso", "Fuso não encontrado.")));

        await ExigirRecusasAsync("uniplus.teste.fuso");
    }

    [Fact(DisplayName = "Sem a declaração de como preencher as vagas, a publicação é recusada sem procurar o cálculo")]
    public async Task ConferirAsync_SemPreenchimento_Recusa()
    {
        _cenario.Vagas = CenarioDoCalculoNaPublicacao.SemOrdemDeOcupacao;

        await ExigirRecusasAsync(PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado);
        await ExigirQueNaoProcurouOCalculoAsync();
    }

    [Fact(DisplayName = "A classificação que vem de fora do sistema é publicada sem cálculo")]
    public async Task ConferirAsync_ClassificacaoImportada_NaoExigeCalculo()
    {
        _cenario.Avaliacao = Importada;
        _cenario.SemCalculo();

        (await ConferirAsync()).Should().Be(CalculoNaPublicacaoConferido.SemCalculo);
        await ExigirQueNaoProcurouOCalculoAsync();
    }

    [Theory(DisplayName = "A correção e o item já recusado não conferem o cálculo")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ConferirAsync_CorrecaoOuItemRecusado_NaoConfere(bool correcao, bool itemRecusado)
    {
        _cenario.SemCalculo();

        CalculoNaPublicacaoConferido resultado = await ConferirAsync(correcao ? Guid.CreateVersion7() : null, itemRecusado);

        resultado.Should().Be(CalculoNaPublicacaoConferido.SemCalculo);
        await ExigirQueNaoProcurouOCalculoAsync();
    }

    [Fact(DisplayName = "Sem o item lido, porque o processo foi recusado, não há o que conferir")]
    public async Task ConferirAsync_ItemNaoLido_NaoConfere() =>
        (await _cenario.Conferencia().ConferirAsync(Pedido(null), ProdutoDoEditalConferido.NaoConsultado, CancellationToken.None))
            .Should().Be(CalculoNaPublicacaoConferido.SemCalculo);

    private async Task<CalculoNaPublicacaoConferido> ExigirRecusasAsync(params string[] codigos)
    {
        CalculoNaPublicacaoConferido resultado = await ConferirAsync();

        Codigos(resultado).Should().Equal(codigos);
        resultado.Calculo.Should().BeNull();
        return resultado;
    }

    private async Task ExigirQueNaoProcurouOCalculoAsync() => await _cenario.Ultimos.DidNotReceiveWithAnyArgs().LerAsync(default!, default);

    private static IEnumerable<string> Codigos(CalculoNaPublicacaoConferido resultado) => resultado.Recusas.Select(static recusa => recusa.Error.Code);

    private Task<CalculoNaPublicacaoConferido> ConferirAsync(Guid? corrige = null, bool itemRecusado = false)
    {
        FieldError[] doItem = itemRecusado ? [new(null, new DomainError("uniplus.teste.item_recusado", "Item recusado."))] : [];
        return _cenario.Conferencia().ConferirAsync(
            Pedido(corrige), new(doItem, [], []) { Declarado = _cenario.Declarado() }, CancellationToken.None);
    }

    private PedidoDoAtoConferido Pedido(Guid? corrige)
    {
        PublicarProdutoDoEditalCommand comando = new(Processo, _cenario.ProdutoId, "5/2027", new DateOnly(2027, 1, 20), "Diretor do CEPS", Guid.CreateVersion7(),
            AtoCorrigidoId: corrige, MotivoDaCorrecao: corrige is null ? null : "Erro de digitação");
        EstadoDoPedidoConferido estado = new(null!, new InstanteDoComando(_cenario.Instante, new DateOnly(2027, 1, 20)));
        return new(comando, PedidoDoAtoDoProcesso.De(comando, []), estado, [], ResultadoDosDocumentos.NaoLido);
    }
}
