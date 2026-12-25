namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaProposta;

/// <summary>O vínculo de quem um curso da proposta convocaria: o que sai, o que é registrado e quando nada se consulta.</summary>
public sealed class ConsultaDosVinculosDaPropostaTests
{
    private readonly CenarioDaProposta _cenario = new();
    private readonly IChamadaRepository _chamadas = Substitute.For<IChamadaRepository>();
    private readonly IAcessoNaFaseDoProcesso _acessos = Substitute.For<IAcessoNaFaseDoProcesso>();
    private readonly INumerosDasInscricoes _numeros = Substitute.For<INumerosDasInscricoes>();
    private readonly IConsultaDoVinculoDasInscricoes _vinculos = Substitute.For<IConsultaDoVinculoDasInscricoes>();

    public ConsultaDosVinculosDaPropostaTests()
    {
        _cenario.ComDocumentoQueDependeDoVinculo();
        Registrando(new AcessoNaFase(ResultadoDoAcesso.Permitido, null));
        Decidindo();
        _numeros.LerAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [PrimeiraInscricao] = "000901", [SegundaInscricao] = "000902" });
        Respondendo(new() { [PrimeiraInscricao] = SituacaoDoVinculoAtivo.ComVinculo, [SegundaInscricao] = SituacaoDoVinculoAtivo.Pendente });
    }

    [Fact(DisplayName = "Cada convocado vem com a sua situação, na ordem da lista e com o mesmo resumo da proposta")]
    public async Task Consultar_ComDocumento_SituacaoDeCadaUm()
    {
        VinculosDaPropostaDto lidos = (await ConsultarAsync(Medicina)).Value!;

        lidos.Convocados.Select(c => (c.NumeroInscricao, c.VinculoAtivo.Codigo, c.VinculoAtivo.Rotulo))
            .Should().Equal(("000901", "COM_VINCULO", "Com vínculo"), ("000902", "PENDENTE", "Ainda não verificado"));
        lidos.ResumoDaProposta.Should().Be(
            (await new ConsultaDaProposta(
                _cenario.Leitura(_chamadas), _acessos, Substitute.For<IAnalisesSemBancaDosConvocados>(), TimeProvider.System)
                .ObterAsync(Pedido(), CancellationToken.None)).Value!.ResumoDaProposta);
    }

    [Fact(DisplayName = "Só as inscrições do curso pedido são registradas e consultadas, uma vez, com a decisão das classes e o registro antes")]
    public async Task Consultar_DecideERegistraAntesDeConsultar()
    {
        await ConsultarAsync(Medicina);

        Received.InOrder(() =>
        {
            _ = _acessos.DecidirClassesAsync(
                Arg.Any<PortaDosDadosDosConvocados>(), SoInternoEPessoal(), Processo, Fase, Arg.Any<CancellationToken>());
            _ = _acessos.RegistrarInscricoesExibidasAsync(
                PermissaoIngresso.ConvocacoesConsultar.Requisito, Processo, Fase, DoCurso(), Arg.Any<CancellationToken>());
            _ = _numeros.LerAsync(Processo, DoCurso(), Arg.Any<CancellationToken>());
            _ = _vinculos.ConsultarAsync(Processo, DoCurso(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Quando nenhum documento depende do vínculo, a situação é não se aplica e nada é consultado")]
    public async Task Consultar_SemDocumento_NaoConsulta()
    {
        _cenario.NaFase(organizadaEmChamadas: true);

        (await ConsultarAsync(Medicina)).Value!.Convocados.Should().HaveCount(2)
            .And.OnlyContain(c => c.VinculoAtivo.Codigo == "NAO_SE_APLICA");
        _vinculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O curso que não classificou ninguém tem a lista vazia, sem consulta")]
    public async Task Consultar_CursoSemClassificado_NaoConsulta()
    {
        _cenario.ComResultado(Classificacao() with { ClassificadosNasVagas = [Classificado(PrimeiraInscricao, Medicina, "AC", 1)] });

        (await ConsultarAsync(Engenharia)).Value!.Convocados.Should().BeEmpty();
        _vinculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O registro recusado devolve a recusa, sem consultar")]
    public async Task Consultar_RegistroRecusado_NaoConsulta()
    {
        DomainError recusa = new("Processo.NaoEncontrado", "Não encontrado.");
        Registrando(new AcessoNaFase(ResultadoDoAcesso.Negado, recusa));

        (await ConsultarAsync(Medicina)).Error.Should().Be(recusa);

        NadaFoiLido();
    }

    [Fact(DisplayName = "O registro que falha impede a consulta e a entrega")]
    public async Task Consultar_RegistroFalha_NaoConsulta()
    {
        _acessos.RegistrarInscricoesExibidasAsync(default!, default, default, default!, default)
            .ThrowsAsyncForAnyArgs(new InvalidOperationException("registro indisponível"));

        await FluentActions.Awaiting(() => ConsultarAsync(Medicina)).Should().ThrowAsync<InvalidOperationException>();

        NadaFoiLido();
    }

    [Fact(DisplayName = "O curso que não está no edital é recusado antes de registrar")]
    public async Task Consultar_CursoForaDoEdital_Recusa()
    {
        (await ConsultarAsync(Guid.CreateVersion7())).Error!.Code.Should().Be(ChamadaErrorCodes.CursoNaoEncontrado);

        _acessos.ReceivedCalls().Should().BeEmpty();
        NadaFoiLido();
    }

    [Fact(DisplayName = "As recusas da proposta chegam todas, antes da conferência do curso")]
    public async Task Consultar_PropostaRecusada_DevolveTodas()
    {
        _cenario.SemResultado(SituacaoDoDefinitivo.SemDefinitivo);
        _cenario.ComReserva(1);

        (await ConsultarAsync(Guid.CreateVersion7())).Errors.Select(recusa => recusa.Error.Code).Should().Equal(
            ChamadaErrorCodes.ClassificacaoNaoPublicada, ChamadaErrorCodes.ListaDeEsperaIndisponivel);
        _acessos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O convocado sem situação é erro de programa, e a mensagem não o identifica")]
    public async Task Consultar_ConvocadoSemSituacao_LancaSemIdentificar()
    {
        Respondendo(new() { [PrimeiraInscricao] = SituacaoDoVinculoAtivo.SemVinculo });

        (await FluentActions.Awaiting(() => ConsultarAsync(Medicina)).Should().ThrowAsync<InvalidOperationException>())
            .Which.Message.Should().Be("Há convocado na proposta sem a situação do vínculo.");
    }

    [Fact(DisplayName = "A representação em texto da resposta não traz dado de pessoa")]
    public async Task ToString_Resposta_SoOTipo()
    {
        VinculosDaPropostaDto lidos = (await ConsultarAsync(Medicina)).Value!;

        lidos.ToString().Should().Be(nameof(VinculosDaPropostaDto));
        lidos.Convocados[0].ToString().Should().Be(nameof(VinculoDoConvocadoDto));
    }

    private static PedidoDaProposta Pedido() => new(Processo, Fase, 1);

    private static IReadOnlyCollection<Guid> DoCurso() =>
        Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { PrimeiraInscricao, SegundaInscricao }));

    private Task<Result<VinculosDaPropostaDto>> ConsultarAsync(Guid ofertaCursoId) =>
        new ConsultaDosVinculosDaProposta(_cenario.Leitura(_chamadas), _acessos, _numeros, _vinculos)
            .ConsultarAsync(Pedido(), ofertaCursoId, CancellationToken.None);

    private static IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)> SoInternoEPessoal() =>
        Arg.Is<IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)>>(classes =>
            classes.Select(par => par.Classificacao).Distinct().Order()
                .SequenceEqual(new[] { ClassificacaoDeProtecao.Interno, ClassificacaoDeProtecao.Pessoal }));

    private void Decidindo()
    {
        PortaDosDadosDosConvocados porta = new();
        _acessos.DecidirClassesAsync(default!, default!, default, default, default).ReturnsForAnyArgs(chamada =>
            new DecisoesDaProjecao(chamada.Arg<IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)>>()
                .ToDictionary(
                    static par => par,
                    par => DecisaoDeAcessoDeTeste.Permitida(porta.Requisito(par.Natureza, par.Classificacao)!))));
    }

    private void Registrando(AcessoNaFase acesso) =>
        _acessos.RegistrarInscricoesExibidasAsync(default!, default, default, default!, default).ReturnsForAnyArgs(acesso);

    private void Respondendo(Dictionary<Guid, SituacaoDoVinculoAtivo> situacoes) =>
        _vinculos.ConsultarAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(situacoes);

    private void NadaFoiLido()
    {
        _numeros.ReceivedCalls().Should().BeEmpty();
        _vinculos.ReceivedCalls().Should().BeEmpty();
    }
}
