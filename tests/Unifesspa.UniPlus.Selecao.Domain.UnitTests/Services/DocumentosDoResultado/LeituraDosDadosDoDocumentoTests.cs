namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDosDadosDoDocumentoTests
{
    private readonly CenarioDoDocumentoDaClassificacao _cenario = new();

    [Fact(DisplayName = "Só a pessoa eliminada em todos os cursos leva o motivo do parecer e os itens do edital")]
    public async Task Ler_Eliminada_LevaOMotivo()
    {
        DadosLidosDoDocumento lidos = await LerAsync();

        EliminacaoPorParecer motivo = lidos.Dados.Inscricoes.Select(static inscricao => inscricao.Motivo)
            .Should().ContainSingle(static item => item != null).Which!;
        motivo.Motivo.Should().Be("Condição fictícia do edital não atendida");
        motivo.ItensDescumpridos.Should().Equal("Item 5.2", "Item 5.1");
    }

    [Fact(DisplayName = "O preliminar mantém o motivo sem ler outro cálculo")]
    public async Task Ler_Preliminar_NaoLeCalculoAnterior()
    {
        DadosLidosDoDocumento lidos = await LerAsync();
        lidos.Dados.Inscricoes.Select(static inscricao => inscricao.Motivo)
            .Should().ContainSingle(static motivo => motivo != null).Which!.Motivo.Should().Be("Condição fictícia do edital não atendida");
        await _cenario.CalculosDasInscricoes.DidNotReceiveWithAnyArgs().LerAsync(default, default, default!, default);
    }

    [Fact(DisplayName = "O documento diz o processo, o item e o município como a versão do cálculo os publicou")]
    public async Task Ler_Versao_DizOProcessoEOItem()
    {
        DadosLidosDoDocumento lidos = await LerAsync();

        (lidos.Resultado.NomeDoProcesso, lidos.Resultado.NomeDoItem).Should().Be(
            ("Processo Seletivo Fictício 2027", "Resultado da classificação"));
        lidos.CasasDaNota.Should().BePositive();
        lidos.ToString().Should().Be($"Dados do documento do cálculo {_cenario.Calculo.Id}");
    }

    [Fact(DisplayName = "Quando a versão não divulga o nome, nenhum nome é lido")]
    public async Task Ler_SemNome_NaoLeNomes()
    {
        _cenario.Publicacao.Divulgacao = null;

        DadosLidosDoDocumento lidos = await LerAsync();

        lidos.Dados.FormaDoNome.Should().BeOfType<SemNome>();
        lidos.Nomes.Should().BeEmpty();
        await _cenario.Nomes.DidNotReceiveWithAnyArgs().LerGravadosAsync(default!, default);
    }

    [Fact(DisplayName = "O cálculo de outro item do edital não é lido como deste")]
    public async Task LerCalculo_DeOutroItem_Falha()
    {
        OcorrenciaDoItemDoEdital outroCiclo = OcorrenciaDoItemDoEdital.Criar(
            _cenario.Item.ProcessoSeletivoId, _cenario.Item.ItemDoEdital, _cenario.Item.CicloDoItem + 1);

        Func<Task> ler = () => _cenario.Leitura().LerCalculoAsync(outroCiclo, _cenario.Calculo.Id, CancellationToken.None);

        await ler.Should().ThrowAsync<InvalidOperationException>();
    }

    private async Task<DadosLidosDoDocumento> LerAsync() =>
        (await _cenario.Leitura().LerAsync(_cenario.Item, _cenario.Calculo, CancellationToken.None)).Value!;
}
