namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que a conferência diz da publicação do resultado de uma chamada: se a conta pode publicar e, depois, o ato e o prazo.</summary>
public sealed class PublicacaoNaConferenciaDaChamadaTests
{
    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new();

    [Fact(DisplayName = "Com a lista pronta e assinada e nada a impedir, a conta pode publicar")]
    public async Task Obter_NadaImpede_PodePublicar()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        _cenario.ListaDe(chamada);

        ConferenciaDoResultadoPreliminarDto conferencia = await ConferenciaAsync(chamada);

        conferencia.PodePublicar.Should().BeTrue();
        conferencia.Ato.Should().BeNull();
        conferencia.Recurso.Should().BeNull();
    }

    [Fact(DisplayName = "Sem a lista, há o que impede, e a conta não pode publicar")]
    public async Task Obter_SemLista_NaoPodePublicar()
    {
        ConferenciaDoResultadoPreliminarDto conferencia = await ConferenciaAsync(ChamadaConcluida());

        conferencia.PodePublicar.Should().BeFalse();
        conferencia.Impedimentos.Select(static impedimento => impedimento.Codigo)
            .Should().Equal(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
    }

    [Fact(DisplayName = "Sem a permissão de publicar os documentos da fase, a conta não pode publicar, mesmo sem impedimento")]
    public async Task Obter_SemPermissaoDePublicar_NaoPodePublicar()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        _cenario.ListaDe(chamada);
        string publicar = PermissaoSelecao.DocumentosDaFasePublicar.Requisito.Permissao;
        _cenario.Chamadas.Verificador.PodeAsync(Arg.Is<PermissionRequirement>(requisito => requisito.Permissao == publicar),
            Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(ResultadoDoAcesso.Negado);

        ConferenciaDoResultadoPreliminarDto conferencia = await ConferenciaAsync(chamada);

        conferencia.PodePublicar.Should().BeFalse();
        conferencia.Impedimentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Depois de publicado, a conferência traz o ato e o prazo de recurso gravados, e a conta não publica de novo")]
    public async Task Obter_Publicado_TrazOAtoEOPrazo()
    {
        ChamadaPublicadaView chamada = await PublicarAsync();

        ConferenciaDoResultadoPreliminarDto conferencia = await ConferenciaAsync(chamada);

        PrazoDeRecurso prazo = _cenario.PrazosGravados.Should().ContainSingle().Subject;
        conferencia.Ato!.Id.Should().Be(_cenario.AtosGravados.Should().ContainSingle().Subject.Id);
        conferencia.Recurso.Should().Be(new PrazoDeRecursoAbertoDto(prazo.InicioDaAdmissao, prazo.InicioDaContagem, prazo.FimExclusivo));
        conferencia.PodePublicar.Should().BeFalse();
        conferencia.Impedimentos.Select(static impedimento => impedimento.Codigo).Should().Equal(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
    }

    private async Task<ChamadaPublicadaView> PublicarAsync()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        Result<AtoPublicadoDto> resposta = await _cenario.PublicarAsync(_cenario.Pedido(chamada));
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        _cenario.ArquivosDasListas.Add(_cenario.Principal);
        _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(_ => _cenario.AtosGravados.ToList());
        _cenario.Chamadas.PrazosDeRecurso.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(_cenario.PrazosGravados);
        return chamada;
    }

    private ChamadaPublicadaView ChamadaConcluida()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarComParecer(chamada);
        return chamada;
    }

    private async Task<ConferenciaDoResultadoPreliminarDto> ConferenciaAsync(ChamadaPublicadaView chamada)
    {
        Result<ConferenciaDoResultadoPreliminarDto> resultado = await _cenario.Chamadas.Conferencia().ObterAsync(
            new(_cenario.ProcessoId, _cenario.Habilitacao.Id, chamada.ChamadaId, _cenario.ProdutoId), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }
}
