namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que a lista das pessoas de um curso mostra a cada conta, e o acesso registrado antes de mostrar.</summary>
public sealed class ConsultaDasPessoasDoCalculoTests
{
    private static readonly string[] Sensiveis = ["situacao", "modalidades", "vaga", "colocacoesNaListaDeEspera", "desempate"];
    private static readonly string[] SemProtecao = ["inscricaoId", "numeroInscricao", "opcao", "eliminada", "posicao", "notaFinal",
        "notaSemAcrescimo", "acrescimoAplicado", "empateSemCriterio", "causasDaEliminacao"];

    [Theory(DisplayName = "O campo que a conta não pode ver não vem na resposta, nem como nulo; o que ela pode ver vem mesmo quando é nulo")]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ListarAsync_CadaPermissao_SoOsCamposDela(bool identificadores, bool sensiveis)
    {
        CenarioDasPessoasDoCalculo cenario = new();

        Result<PaginaDasPessoasDoCalculo> resultado = await cenario.ListarAsync(Conta(identificadores, sensiveis));

        string[] esperados = [.. SemProtecao, .. identificadores ? ["nome"] : Array.Empty<string>(), .. sensiveis ? Sensiveis : []];
        cenario.Resposta.Escrever(resultado.Value!.Itens).EnumerateArray().Should().HaveCount(6)
            .And.AllSatisfy(pessoa => pessoa.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(esperados));
    }

    [Fact(DisplayName = "Sem a permissão, o valor não chega à resposta mesmo antes de o campo ser omitido, e o nome nem é lido")]
    public async Task ListarAsync_SemPermissao_NaoPreencheNemLe()
    {
        CenarioDasPessoasDoCalculo cenario = new();

        Result<PaginaDasPessoasDoCalculo> resultado = await cenario.ListarAsync(Conta());

        resultado.Value!.Itens.Should().OnlyContain(static pessoa => pessoa.Nome == null && pessoa.Situacao == null && pessoa.Modalidades == null
            && pessoa.Vaga == null && pessoa.ColocacoesNaListaDeEspera == null && pessoa.Desempate == null);
        resultado.Value.Itens.Count(static pessoa => pessoa.Eliminada).Should().Be(1);
        await cenario.Inscricoes.DidNotReceiveWithAnyArgs().ObterResumosAsync(default, default!, default!, default);
    }

    [Fact(DisplayName = "O nome é o que a pessoa escolheu para ser chamada, e o CPF não é lido")]
    public async Task ListarAsync_NomeSocial()
    {
        CenarioDasPessoasDoCalculo cenario = new()
        {
            Nome = static pessoa => pessoa == 0 ? PersonasDeTeste.NomeSocialFernandaDrumond : PersonasDeTeste.Candidatas[pessoa].Nome,
        };

        Result<PaginaDasPessoasDoCalculo> resultado = await cenario.ListarAsync(Conta(identificadores: true));

        resultado.Value!.Itens[0].Nome.Should().Be(PersonasDeTeste.NomeSocialFernandaDrumond);
        await cenario.Inscricoes.Received(1).ObterResumosAsync(cenario.Calculo.ProcessoSeletivoId,
            Arg.Is<IReadOnlyList<Guid>>(ids => ids.SequenceEqual(cenario.Ids)), new(Nome: true, Cpf: false), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Cada pessoa da página tem um registro, com a permissão do dado mais protegido que a resposta mostra")]
    [InlineData(false, false, "selecao:classificacao:consultar")]
    [InlineData(true, false, "selecao:dados-identificadores:consultar")]
    [InlineData(false, true, "selecao:dados-sensiveis:consultar")]
    [InlineData(true, true, "selecao:dados-sensiveis:consultar")]
    public async Task ListarAsync_RegistraCadaPessoaDaPagina(bool identificadores, bool sensiveis, string permissao)
    {
        CenarioDasPessoasDoCalculo cenario = new();
        DecisoesDeAcessoDeTeste conta = Conta(identificadores, sensiveis);

        await cenario.ListarAsync(conta, pagina: new(null, null, 2, PaginationDirection.Next));

        await conta.RegistrouCadaInscricaoComAsync(permissao, cenario.Ids[..2]);
        await conta.NaoRegistrouNadaAsync();
    }

    [Fact(DisplayName = "Se o acesso não pode ser registrado, a consulta falha sem ler nome nenhum")]
    public async Task ListarAsync_RegistroNaoGravado_Falha()
    {
        CenarioDasPessoasDoCalculo cenario = new();
        DecisoesDeAcessoDeTeste conta = Conta(identificadores: true, sensiveis: true);
        conta.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("indisponível"))));

        Func<Task> listar = () => cenario.ListarAsync(conta);

        await listar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await cenario.Inscricoes.DidNotReceiveWithAnyArgs().ObterResumosAsync(default, default!, default!, default);
    }

    [Fact(DisplayName = "O registro do acesso vem antes da leitura dos nomes")]
    public async Task ListarAsync_RegistraAntesDeLerOsNomes()
    {
        CenarioDasPessoasDoCalculo cenario = new();
        DecisoesDeAcessoDeTeste conta = Conta(identificadores: true);

        await cenario.ListarAsync(conta);

        Received.InOrder(() =>
        {
            _ = conta.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
            _ = cenario.Inscricoes.ObterResumosAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>());
        });
    }

    [Theory(DisplayName = "Sem poder ver dados sensíveis, o filtro que os revela é recusado antes de qualquer leitura")]
    [InlineData(SituacaoNoCurso.Classificada, null, false)]
    [InlineData(SituacaoNoCurso.NaoClassificada, null, false)]
    [InlineData(null, "AC", false)]
    [InlineData(null, null, true)]
    [InlineData(SituacaoNoCurso.Eliminada, "AC", false)]
    public async Task ListarAsync_FiltroQueRevela_Recusado(SituacaoNoCurso? situacao, string? modalidade, bool remanejadas)
    {
        CenarioDasPessoasDoCalculo cenario = new();
        DecisoesDeAcessoDeTeste conta = Conta(identificadores: true);

        Result<PaginaDasPessoasDoCalculo> resultado = await cenario.ListarAsync(conta, new(situacao, modalidade, remanejadas));

        resultado.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.SemPermissaoNaUnidade);
        cenario.Calculos.ReceivedCalls().Concat(cenario.Pessoas.ReceivedCalls()).Should().BeEmpty();
        string exigida = PermissaoSelecao.DadosSensiveisConsultar.Codigo;
        await conta.Verificador.Received(1).ExigirAsync(Arg.Is<PermissionRequirement>(r => r.Permissao == exigida),
            Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "A permissão retirada depois de o curso ser lido, a da consulta ou a do filtro, recusa a lista sem mostrar ninguém")]
    [InlineData(true, "ProcessoSeletivo.NaoEncontrado")]
    [InlineData(false, ProcessoSeletivoErrorCodes.SemPermissaoNaUnidade)]
    public async Task ListarAsync_PermissaoRetiradaDuranteOPedido_Recusa(bool aDaConsulta, string codigo)
    {
        CenarioDasPessoasDoCalculo cenario = new();
        DecisoesDeAcessoDeTeste conta = Conta(identificadores: true, sensiveis: true);
        cenario.Pessoas.When(static pessoas => pessoas.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()))
            .Do(_ => conta.Retirar(aDaConsulta ? PermissaoSelecao.ClassificacaoConsultar : PermissaoSelecao.DadosSensiveisConsultar));

        Result<PaginaDasPessoasDoCalculo> resultado = await cenario.ListarAsync(conta, new(null, "AC", false));

        resultado.Error!.Code.Should().Be(codigo);
        await cenario.Inscricoes.DidNotReceiveWithAnyArgs().ObterResumosAsync(default, default!, default!, default);
    }

    [Fact(DisplayName = "Quem só consulta a classificação pode filtrar pelos eliminados, que toda resposta já mostra")]
    public async Task ListarAsync_SoEliminadas_AceitaSemPermissao()
    {
        CenarioDasPessoasDoCalculo cenario = new();

        Result<PaginaDasPessoasDoCalculo> resultado = await cenario.ListarAsync(Conta(), new(SituacaoNoCurso.Eliminada, null, false));

        resultado.Value!.Itens.Should().ContainSingle().Which.InscricaoId.Should().Be(cenario.Ids[5]);
    }

    [Fact(DisplayName = "Sem a permissão de consultar a classificação, o processo é dado como inexistente, nada é lido e a recusa fica registrada")]
    public async Task ListarAsync_SemAPermissaoDaConsulta_NaoEncontrado()
    {
        CenarioDasPessoasDoCalculo cenario = new();
        DecisoesDeAcessoDeTeste conta = new("nestor.sem.consulta", PermissaoSelecao.DadosSensiveisConsultar, PermissaoSelecao.DadosIdentificadoresConsultar);

        Result<PaginaDasPessoasDoCalculo> resultado = await cenario.ListarAsync(conta);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        cenario.Calculos.ReceivedCalls().Concat(cenario.Pessoas.ReceivedCalls()).Concat(cenario.Versoes!.ReceivedCalls()).Should().BeEmpty();
        await conta.Verificador.Received(1).RegistrarDesfechoAsync(Arg.Is<IReadOnlyList<DecisaoDeAcesso>>(static decisoes =>
            decisoes.Count == 1 && decisoes[0].Resultado == ResultadoDoAcesso.Negado), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O cálculo de outro item e o curso fora do cálculo são recusados, cada um com o seu código")]
    public async Task ListarAsync_ForaDoCalculo_NaoEncontrado()
    {
        CenarioDasPessoasDoCalculo cenario = new();

        (await cenario.ListarAsync(Conta(), calculo: Guid.CreateVersion7())).Error!.Code.Should().Be(CalculoDaClassificacaoErrorCodes.CalculoNaoEncontrado);
        (await cenario.ListarAsync(Conta(), curso: Guid.CreateVersion7())).Error!.Code.Should().Be(CalculoDaClassificacaoErrorCodes.CursoForaDoCalculo);
    }

    internal static DecisoesDeAcessoDeTeste Conta(bool identificadores = false, bool sensiveis = false) => new("odete.consulta",
        [PermissaoSelecao.ClassificacaoConsultar, .. identificadores ? [PermissaoSelecao.DadosIdentificadoresConsultar] : Array.Empty<PermissaoSelecao>(),
            .. sensiveis ? [PermissaoSelecao.DadosSensiveisConsultar] : Array.Empty<PermissaoSelecao>()]);
}
