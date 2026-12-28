namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O detalhe de uma pessoa: a linha da lista, para quem pode vê-la, com as edições do ENEM comparadas.</summary>
public sealed class DetalheDaPessoaDoCalculoTests
{
    private static readonly string[] Areas = ["REDACAO", "CIENCIAS_DA_NATUREZA", "CIENCIAS_HUMANAS", "LINGUAGENS", "MATEMATICA"];
    private readonly CenarioDasPessoasDoCalculo _cenario = new();

    [Theory(DisplayName = "O detalhe traz os mesmos campos e valores da lista para a mesma conta, e as edições para todas")]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ObterAsync_CadaPermissao_ALinhaDaListaMaisAsEdicoes(bool identificadores, bool sensiveis)
    {
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta(identificadores, sensiveis);
        JsonElement naLista = _cenario.Resposta.Escrever((await _cenario.ListarAsync(conta)).Value!.Itens)[3];

        JsonElement detalhe = _cenario.Resposta.Escrever((await _cenario.ObterAsync(conta, _cenario.Ids[3])).Value!);

        Campos(detalhe).Should().BeEquivalentTo([.. Campos(naLista), "edicoes"]);
        naLista.EnumerateObject().Should().AllSatisfy(campo => detalhe.GetProperty(campo.Name).GetRawText().Should().Be(campo.Value.GetRawText(), campo.Name));
        (detalhe.TryGetProperty("nome", out _), detalhe.TryGetProperty("modalidades", out _)).Should().Be((identificadores, sensiveis));
        detalhe.GetProperty("edicoes").GetArrayLength().Should().Be(1);
    }

    [Fact(DisplayName = "A edição válida usada diz o valor com e sem o acréscimo, as cinco notas e por que foi a escolhida")]
    public async Task ObterAsync_EdicaoValida()
    {
        EdicaoDaPessoaNoCalculoDto edicao = (await EdicoesAsync(0)).Should().ContainSingle().Which;

        (edicao.Edicao, edicao.Situacao.Codigo, edicao.Valor, edicao.ValorSemAcrescimo).Should().Be(("2025", "VALIDA", 805m, 700m));
        (edicao.Usada, edicao.MotivoDaEscolha!.Codigo, edicao.AreaDoDesempate, edicao.ZeroPorAusencia).Should().Be((true, "SO_UMA_EDICAO_VALIDA", null, false));
        edicao.NotasDasAreas.Select(static nota => nota.Area.Codigo).Should().Equal(Areas);
        edicao.NotasDasAreas.Should().OnlyContain(static nota => nota.Nota == 600m && nota.Presente);
        edicao.NotasDasAreas[4].Area.Rotulo.Should().Be("Matemática e suas Tecnologias");
        edicao.Causas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A edição eliminada de quem tem outra válida mantém os valores e as notas, com a causa, e não é a usada")]
    public async Task ObterAsync_EdicaoEliminadaComOutraValida()
    {
        DetalheDaPessoaDoCalculoDto pessoa = await PessoaAsync(1);

        pessoa.Edicoes.Select(static edicao => (edicao.Edicao, edicao.Situacao.Codigo, edicao.Usada)).Should().Equal(("2024", "ELIMINADA", false), ("2025", "VALIDA", true));
        EdicaoDaPessoaNoCalculoDto eliminada = pessoa.Edicoes[0];
        (eliminada.Valor, eliminada.ValorSemAcrescimo, eliminada.MotivoDaEscolha).Should().Be((796.1234m, 796.1234m, null));
        eliminada.NotasDasAreas.Should().HaveCount(5);
        eliminada.Causas.Should().ContainSingle().Which.Descricao.Should().Be("Nota abaixo de 400 em Redação");
        (pessoa.Eliminada, pessoa.CausasDaEliminacao.Count).Should().Be((false, 0));
    }

    [Fact(DisplayName = "Quem foi eliminado tem na edição sem Redação o zero por ausência, e na sem resultado os valores nulos com a causa")]
    public async Task ObterAsync_AusenciaNaRedacaoESemResultado()
    {
        DetalheDaPessoaDoCalculoDto pessoa = await PessoaAsync(5);
        (EdicaoDaPessoaNoCalculoDto ausente, EdicaoDaPessoaNoCalculoDto semResultado) = (pessoa.Edicoes[0], pessoa.Edicoes[1]);

        (ausente.Edicao, ausente.Situacao.Codigo, ausente.Valor, ausente.ValorSemAcrescimo, ausente.ZeroPorAusencia).Should().Be(("2024", "ELIMINADA", 380m, 380m, true));
        ausente.NotasDasAreas.Select(static nota => (nota.Nota, nota.Presente)).Should().Equal((0m, false), (600m, true), (600m, true), (600m, true), (600m, true));
        (semResultado.Edicao, semResultado.Situacao.Codigo, semResultado.Situacao.Rotulo).Should().Be(("2025", "SEM_RESULTADO", "Sem resultado no INEP"));
        (semResultado.Valor, semResultado.ValorSemAcrescimo, semResultado.NotasDasAreas.Count, semResultado.ZeroPorAusencia).Should().Be((null, null, 0, false));
        semResultado.Causas.Should().Equal(new CausaDaEliminacaoDto("SEM_RESULTADO", "Sem resultado no INEP", "Sem resultado no INEP"));
        pessoa.Edicoes.Should().OnlyContain(static edicao => !edicao.Usada && edicao.MotivoDaEscolha == null && edicao.AreaDoDesempate == null);
        pessoa.CausasDaEliminacao.Select(static causa => causa.Causas).Should().BeEquivalentTo(
            pessoa.Edicoes.Select(static edicao => edicao.Causas), static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "A consulta da equipe mantém o corte e a falta na edição sem Redação")]
    public async Task ObterAsync_FaltaNaRedacao_MostraTodasAsCausasDaEdicao()
    {
        DetalheDaPessoaDoCalculoDto pessoa = await PessoaAsync(5);

        pessoa.Edicoes[0].Causas.Select(static causa => causa.Descricao).Should().Equal(
            "Falta em dia de prova do ENEM", "Nota abaixo de 400 em Redação");
        pessoa.Edicoes[1].Causas.Single().Descricao.Should().Be("Sem resultado no INEP");
    }

    [Fact(DisplayName = "Entre duas edições com a mesma nota, só a usada diz a área que decidiu, com o nome que o edital dá a ela")]
    public async Task ObterAsync_DesempatePorArea()
    {
        IReadOnlyList<EdicaoDaPessoaNoCalculoDto> edicoes = await EdicoesAsync(2);

        edicoes.Select(static edicao => (edicao.Edicao, edicao.Valor, edicao.Usada, edicao.MotivoDaEscolha?.Codigo, edicao.AreaDoDesempate))
            .Should().Equal(("2024", 750m, false, null, null), ("2025", 750m, true, "DESEMPATE_POR_AREA", new AreaDoEnemNoCalculoDto("REDACAO", "Redação")));
    }

    [Fact(DisplayName = "A inscrição de outro curso do cálculo tem a mesma resposta da que não existe, e nenhum acesso é registrado")]
    public async Task ObterAsync_InscricaoForaDoCurso_MesmaRespostaDaInexistente()
    {
        CenarioDasPessoasDoCalculo doisCursos = new(ResultadosDaClassificacaoDeTeste.Interrompida, ResultadosDaClassificacaoDeTeste.InscricoesDaInterrompida);
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta(identificadores: true, sensiveis: true);
        OfertaDoCalculo outro = doisCursos.Calculo.Ofertas.Single(oferta => oferta.OfertaCursoOrigemId != doisCursos.Curso);

        DomainError deOutroCurso = (await doisCursos.ObterAsync(conta, doisCursos.Ids[2])).Error!;
        DomainError inexistente = (await doisCursos.ObterAsync(conta, Guid.CreateVersion7())).Error!;

        deOutroCurso.Code.Should().Be(CalculoDaClassificacaoErrorCodes.PessoaNaoEncontradaNoCurso);
        deOutroCurso.Should().Be(inexistente);
        await conta.NaoRegistrouNadaAsync();
        await conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await doisCursos.Inscricoes.DidNotReceiveWithAnyArgs().ObterResumosAsync(default, default!, default!, default);
        (await doisCursos.ObterAsync(conta, doisCursos.Ids[2], curso: outro.OfertaCursoOrigemId)).IsSuccess.Should().BeTrue("a pessoa está no outro curso");
    }

    [Fact(DisplayName = "O cálculo de outro item e o curso fora do cálculo têm as recusas da lista")]
    public async Task ObterAsync_ForaDoCalculo_NaoEncontrado()
    {
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta();

        (await _cenario.ObterAsync(conta, _cenario.Ids[0], calculo: Guid.CreateVersion7())).Error!.Code.Should().Be(CalculoDaClassificacaoErrorCodes.CalculoNaoEncontrado);
        (await _cenario.ObterAsync(conta, _cenario.Ids[0], curso: Guid.CreateVersion7())).Error!.Code.Should().Be(CalculoDaClassificacaoErrorCodes.CursoForaDoCalculo);
    }

    [Fact(DisplayName = "Sem a permissão de consultar a classificação, o processo é dado como inexistente, nada é lido e a recusa fica registrada")]
    public async Task ObterAsync_SemAPermissaoDaConsulta_NaoEncontrado()
    {
        DecisoesDeAcessoDeTeste conta = new("nestor.sem.consulta", PermissaoSelecao.DadosSensiveisConsultar, PermissaoSelecao.DadosIdentificadoresConsultar);

        (await _cenario.ObterAsync(conta, _cenario.Ids[0])).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        _cenario.Calculos.ReceivedCalls().Concat(_cenario.Pessoas.ReceivedCalls()).Concat(_cenario.Versoes!.ReceivedCalls()).Should().BeEmpty();
        await conta.Verificador.Received(1).RegistrarDesfechoAsync(Arg.Is<IReadOnlyList<DecisaoDeAcesso>>(static decisoes =>
            decisoes.Count == 1 && decisoes[0].Resultado == ResultadoDoAcesso.Negado), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O detalhe lê do curso só a pessoa pedida")]
    public async Task ObterAsync_LeSoAPedida()
    {
        await PessoaAsync(0);

        await _cenario.Pessoas.Received(1).ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), _cenario.Ids[0], Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Cada classe que a conta pode ver gera um registro do acesso à pessoa pedida, numa gravação só, e a negada não gera nenhum")]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ObterAsync_UmRegistroPorClassePermitida(bool identificadores, bool sensiveis)
    {
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta(identificadores, sensiveis);

        await _cenario.ObterAsync(conta, _cenario.Ids[4]);

        await conta.RegistrouAsPermitidasAsync([PermissaoSelecao.ClassificacaoConsultar.Codigo,
            .. identificadores ? [PermissaoSelecao.DadosIdentificadoresConsultar.Codigo] : Array.Empty<string>(),
            .. sensiveis ? [PermissaoSelecao.DadosSensiveisConsultar.Codigo] : Array.Empty<string>()]);
        conta.DecisoesRegistradas().Cast<DecisaoPermitida>().Should().AllSatisfy(permitida =>
            (permitida.Resource.ResourceTipo, permitida.Resource.ResourceId, permitida.Resource.InscricaoId).Should().Be((ResourceTiposSelecao.Inscricao, _cenario.Ids[4], _cenario.Ids[4])));
        await conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact(DisplayName = "O acesso é registrado antes da leitura do nome")]
    public async Task ObterAsync_RegistraAntesDeLerONome()
    {
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta(identificadores: true);

        await _cenario.ObterAsync(conta, _cenario.Ids[4]);

        Received.InOrder(() =>
        {
            _ = conta.Verificador.RegistrarDesfechoAsync(Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Projecao, Arg.Any<CancellationToken>());
            _ = _cenario.Inscricoes.ObterResumosAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Se o acesso não pode ser registrado, o detalhe falha sem ler o nome")]
    public async Task ObterAsync_RegistroNaoGravado_Falha()
    {
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta(identificadores: true, sensiveis: true);
        conta.Verificador.RegistrarDesfechoAsync(default!, default, default)
            .ReturnsForAnyArgs(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("indisponível"))));

        Func<Task> obter = () => _cenario.ObterAsync(conta, _cenario.Ids[0]);

        await obter.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().ObterResumosAsync(default, default!, default!, default);
    }

    [Fact(DisplayName = "A representação em texto não mostra o nome nem as notas")]
    public async Task ToString_SoOIdentificador()
    {
        DetalheDaPessoaDoCalculoDto pessoa = await PessoaAsync(0);

        pessoa.ToString().Should().Be($"DetalheDaPessoaDoCalculoDto {_cenario.Ids[0]}");
        pessoa.Edicoes[0].ToString().Should().Be("EdicaoDaPessoaNoCalculoDto 2025");
        pessoa.Edicoes[0].NotasDasAreas[0].ToString().Should().Be("NotaDaAreaNoCalculoDto REDACAO");
    }

    private static IEnumerable<string> Campos(JsonElement objeto) => objeto.EnumerateObject().Select(static campo => campo.Name);

    private async Task<DetalheDaPessoaDoCalculoDto> PessoaAsync(int pessoa) =>
        (await _cenario.ObterAsync(ConsultaDasPessoasDoCalculoTests.Conta(identificadores: true, sensiveis: true), _cenario.Ids[pessoa])).Value!;

    private async Task<IReadOnlyList<EdicaoDaPessoaNoCalculoDto>> EdicoesAsync(int pessoa) => (await PessoaAsync(pessoa)).Edicoes;
}
