namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

/// <summary>A correção de um item publica o mesmo cálculo da classificação do ato que ela corrige.</summary>
public sealed class CalculoRepetidoNaCorrecaoDoItemTests
{
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();
    private readonly ProdutoDaFase _preliminar;
    private readonly ProdutoDaFase _definitivo;
    private readonly List<AtoDoProcesso> _atosGravados = [];
    private readonly List<PublicacaoDoCalculo> _ligacoesGravadas = [];

    public CalculoRepetidoNaCorrecaoDoItemTests()
    {
        (_preliminar, _definitivo) = _cenario.ParNaMesmaFase();
        _ = _cenario.Atos.AdicionarAsync(Arg.Do<AtoDoProcesso>(_atosGravados.Add), Arg.Any<CancellationToken>());
        _cenario.PublicacoesDoCalculo.Adicionar(Arg.Do<PublicacaoDoCalculo>(_ligacoesGravadas.Add));
    }

    [Fact(DisplayName = "A correção repete o cálculo do ato corrigido")]
    public async Task Correcao_DeAtoComCalculo_RepeteOCalculo()
    {
        PublicacaoDoCalculo daOriginal = LigadoAoCalculo(_cenario.Publicado(Materia, _preliminar.Id));

        await PublicarAsync(corrige: daOriginal.AtoDoProcessoId);

        ExigirLigacaoDoAtoGravado(daOriginal.CalculoId);
    }

    [Fact(DisplayName = "A correção da correção repete o cálculo da primeira correção")]
    public async Task CorrecaoDaCorrecao_RepeteOCalculo()
    {
        PublicacaoDoCalculo daOriginal = LigadoAoCalculo(_cenario.Publicado(Materia, _preliminar.Id));
        await PublicarAsync(corrige: daOriginal.AtoDoProcessoId);
        AtoDoProcesso primeira = _atosGravados.Should().ContainSingle().Subject;
        ConhecerCorrecao(primeira, _ligacoesGravadas.Should().ContainSingle().Subject);
        _atosGravados.Clear();
        _ligacoesGravadas.Clear();

        await PublicarAsync(corrige: primeira.Id);

        ExigirLigacaoDoAtoGravado(daOriginal.CalculoId);
    }

    [Fact(DisplayName = "A correção de ato sem cálculo também fica sem cálculo")]
    public async Task Correcao_DeAtoSemCalculo_NaoGravaLigacao()
    {
        AtoDoProcesso original = _cenario.Publicado(Materia, _preliminar.Id);

        await PublicarAsync(corrige: original.Id);

        _atosGravados.Should().ContainSingle();
        _ligacoesGravadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A primeira publicação do item que não divulga a classificação não grava cálculo nem o procura")]
    public async Task PrimeiraPublicacao_NaoGravaLigacao()
    {
        await PublicarAsync(corrige: null);

        _atosGravados.Should().ContainSingle();
        _ligacoesGravadas.Should().BeEmpty();
        await _cenario.PublicacoesDoCalculo.DidNotReceive().ObterDoAtoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O cálculo do ato corrigido não é lido quando a correção é recusada")]
    public async Task CorrecaoRecusada_NaoLeOCalculo()
    {
        AtoDoProcesso doPreliminar = _cenario.Publicado(Materia, _preliminar.Id);
        LigadoAoCalculo(doPreliminar);
        _cenario.Publicado(Materia, _definitivo.Id);

        await _cenario.DeveRecusar(_cenario.Comando(_definitivo.Id, corrige: doPreliminar.Id), AtoDoProcessoErrorCodes.AtoCorrigidoNaoEhDoProduto);

        await _cenario.PublicacoesDoCalculo.DidNotReceive().ObterDoAtoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O item que a versão vigente não declara é recusado sem ler o cálculo do ato corrigido")]
    public async Task ItemNaoDeclarado_NaoLeOCalculo()
    {
        PublicacaoDoCalculo daOriginal = LigadoAoCalculo(_cenario.Publicado(Materia, _preliminar.Id));

        await _cenario.DeveRecusar(_cenario.Comando(Guid.CreateVersion7(), corrige: daOriginal.AtoDoProcessoId), AtoDoProcessoErrorCodes.ProdutoNaoDeclarado);

        await _cenario.PublicacoesDoCalculo.DidNotReceive().ObterDoAtoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A recusa do registro central descarta o ato e a ligação, sem salvar")]
    public async Task RegistroCentralRecusa_DescartaALigacao()
    {
        PublicacaoDoCalculo daOriginal = LigadoAoCalculo(_cenario.Publicado(Materia, _preliminar.Id));
        _cenario.Registro.RegistrarAsync(Arg.Any<AtoNormativoPublicado>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(new DomainError("RegistroCentral.Recusa", "Recusado.")));

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(_preliminar.Id, corrige: daOriginal.AtoDoProcessoId));

        resposta.Error!.Code.Should().Be("RegistroCentral.Recusa");
        await _cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        _cenario.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "A falha ao ler o cálculo do ato corrigido impede a publicação, em vez de publicar sem cálculo")]
    public async Task FalhaAoLerOCalculo_NaoPublica()
    {
        AtoDoProcesso original = _cenario.Publicado(Materia, _preliminar.Id);
        _cenario.PublicacoesDoCalculo.ObterDoAtoAsync(original.Id, Arg.Any<CancellationToken>()).ThrowsAsync(new TimeoutException());

        await FluentActions.Awaiting(() => _cenario.Publicar(_cenario.Comando(_preliminar.Id, corrige: original.Id))).Should().ThrowAsync<TimeoutException>();

        _atosGravados.Should().BeEmpty();
        await _cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private async Task PublicarAsync(Guid? corrige)
    {
        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(_preliminar.Id, corrige: corrige));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        await _cenario.UnitOfWork.Received().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private void ExigirLigacaoDoAtoGravado(Guid calculoId)
    {
        AtoDoProcesso correcao = _atosGravados.Should().ContainSingle().Subject;
        PublicacaoDoCalculo ligacao = _ligacoesGravadas.Should().ContainSingle().Subject;
        (ligacao.AtoDoProcessoId, ligacao.ProcessoSeletivoId, ligacao.CalculoId).Should().Be((correcao.Id, _cenario.ProcessoId, calculoId));
    }

    private PublicacaoDoCalculo LigadoAoCalculo(AtoDoProcesso original) => Conhecida(PublicacaoDoCalculo.Registrar(
        original, Guid.CreateVersion7(), OcorrenciaDoItemDoEdital.Criar(_cenario.ProcessoId, original.ItemDoEdital!, original.CicloDoItem!.Value)));

    private void ConhecerCorrecao(AtoDoProcesso correcao, PublicacaoDoCalculo ligacao)
    {
        _cenario.AtosDoProcesso.Add(correcao);
        _cenario.Atos.ObterProcessoDoAtoAsync(correcao.Id, Arg.Any<CancellationToken>()).Returns(_cenario.ProcessoId);
        _cenario.Atos.ListarCadeiaDeCorrecaoAsync(correcao.Id, Arg.Any<CancellationToken>()).Returns([correcao.Id, correcao.AtoCorrigidoId!.Value]);
        Conhecida(ligacao);
    }

    private PublicacaoDoCalculo Conhecida(PublicacaoDoCalculo ligacao)
    {
        _cenario.PublicacoesDoCalculo.ObterDoAtoAsync(ligacao.AtoDoProcessoId, Arg.Any<CancellationToken>()).Returns(ligacao);
        return ligacao;
    }
}
