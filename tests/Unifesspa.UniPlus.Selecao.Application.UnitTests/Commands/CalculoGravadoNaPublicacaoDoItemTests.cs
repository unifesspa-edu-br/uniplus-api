namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CalculoGravadoNaPublicacaoDoItemTests
{
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();
    private readonly ProdutoDaFase _preliminar;

    public CalculoGravadoNaPublicacaoDoItemTests() => (_preliminar, _) = _cenario.ParNaMesmaFase();

    [Fact(DisplayName = "O ato da primeira publicação fica ligado ao cálculo conferido")]
    public async Task PublicarAsync_ComCalculo_LigaOAto()
    {
        CalculoAPublicar calculo = new(Guid.CreateVersion7(), OcorrenciaDoItemDoEdital.Criar(
            _cenario.ProcessoId, _cenario.ItensDoCronograma[_preliminar.Id].Chave, PublicacaoDoItemDoEdital.PrimeiroCiclo));
        AtoAPublicar ato = (await _cenario.Preparacao().PrepararAsync(_cenario.Comando(_preliminar.Id), _cenario.FaseDoItem.FaseId, CancellationToken.None)).Value!;

        (await _cenario.Publicacao().PublicarAsync(ato with { Calculo = calculo }, CancellationToken.None)).Resposta.IsSuccess.Should().BeTrue();

        _cenario.PublicacoesDoCalculo.Received(1).Adicionar(Arg.Is<PublicacaoDoCalculo>(
            ligacao => ligacao!.CalculoId == calculo.CalculoId && ligacao.ProcessoSeletivoId == _cenario.ProcessoId));
    }
}
