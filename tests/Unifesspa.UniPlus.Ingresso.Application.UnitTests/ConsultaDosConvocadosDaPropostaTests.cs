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

/// <summary>A lista dos convocados de um curso da proposta: o que sai, o que é registrado e o que não é lido.</summary>
public sealed class ConsultaDosConvocadosDaPropostaTests
{
    private const string DadoDoFada = "SOLICITA_FATOR_ATENUACAO";

    private readonly CenarioDaProposta _cenario = new();
    private readonly IChamadaRepository _chamadas = Substitute.For<IChamadaRepository>();
    private readonly IAcessoNaFaseDoProcesso _acessos = Substitute.For<IAcessoNaFaseDoProcesso>();
    private readonly INumerosDasInscricoes _numeros = Substitute.For<INumerosDasInscricoes>();
    private readonly IIdentificacaoDasInscricoes _identificacoes = Substitute.For<IIdentificacaoDasInscricoes>();

    private ClassificacaoDeProtecao[] _permitidas =
    [
        ClassificacaoDeProtecao.Interno, ClassificacaoDeProtecao.Pessoal, ClassificacaoDeProtecao.Identificador,
        ClassificacaoDeProtecao.Sensivel,
    ];

    public ConsultaDosConvocadosDaPropostaTests()
    {
        // Na Medicina, quem ocupou a segunda vaga é quem tem a melhor classificação.
        _cenario.ComResultado(Classificacao() with
        {
            ClassificadosNasVagas =
            [
                Classificado(PrimeiraInscricao, Medicina, "AC", 1) with { Desempenho = new(7, "800.50", null) },
                Classificado(SegundaInscricao, Medicina, "LB_PPI", 2, "LB_Q") with { Desempenho = new(3, "812.34", true) },
                Classificado(TerceiraInscricao, Engenharia, "AC", 1),
            ],
        });
        DecidindoSoOQueSePede();
        Registrando(new AcessoNaFase(ResultadoDoAcesso.Permitido, null));
        ComOsDadosDasPessoas();
    }

    [Fact(DisplayName = "A lista vem pela ordem de classificação, com os dados das pessoas e o mesmo resumo da consulta dos totais")]
    public async Task Listar_TodasAsPermissoes_ListaCompleta()
    {
        ConvocadosDaPropostaDto lista = (await ListarAsync(Medicina)).Value!;

        lista.Convocados.Select(c => (c.NumeroInscricao, c.OrdemDeClassificacao, c.OrdemDePreenchimento))
            .Should().Equal(("000902", 3, 2), ("000901", 7, 1));
        lista.Convocados.Select(c => (c.Nome, c.CpfMascarado))
            .Should().Equal(("Kevin Carvalho", "***.222.222-**"), ("Ariel Drumond", "***.111.111-**"));
        lista.Convocados.Should().OnlyContain(c => c.Tipo.Codigo == "VAGA");
        lista.ResumoDaProposta.Should().Be(
            (await new ConsultaDaProposta(
                _cenario.Leitura(_chamadas), _acessos, Substitute.For<IAnalisesSemBancaDosConvocados>(), TimeProvider.System).ObterAsync(Pedido(), CancellationToken.None)).Value!.ResumoDaProposta);
    }

    [Fact(DisplayName = "A nota sai igual ao texto que o resultado publicado traz, inclusive o zero final")]
    public async Task Listar_Nota_IgualAoResultado() =>
        (await ListarAsync(Medicina)).Value!.Convocados.Select(c => c.NotaFinal).Should().Equal("812.34", "800.50");

    [Fact(DisplayName = "Na vaga remanejada, a modalidade da vaga difere da modalidade da convocação; nas demais é a mesma")]
    public async Task Listar_VagaRemanejada_TrazAsDuasModalidades()
    {
        ConvocadosDaPropostaDto lista = (await ListarAsync(Medicina)).Value!;

        lista.Convocados.Select(c => (c.ModalidadeDaConvocacao!.Codigo, c.ModalidadeDaVaga!.Codigo))
            .Should().Equal(("LB_PPI", "LB_Q"), ("AC", "AC"));
        lista.Convocados[0].ModalidadesConcorridas.Should().Equal(
            new ModalidadeDaPropostaDto("AC", "Ampla concorrência"), new ModalidadeDaPropostaDto("LB_PPI", "Cota PPI"));
    }

    [Fact(DisplayName = "No processo com FADA, cada pessoa mostra se pediu o acréscimo, pelo dado que a versão do edital cita")]
    public async Task Listar_ProcessoComFada_MostraQuemPediu()
    {
        _cenario.ComFada(DadoDoFada);

        ConvocadosDaPropostaDto lista = (await ListarAsync(Medicina)).Value!;

        lista.Convocados.Select(c => (c.NumeroInscricao, c.SolicitouFada)).Should().Equal(("000902", false), ("000901", true));
    }

    [Fact(DisplayName = "No processo sem FADA, o campo do pedido não vem e nada é lido sobre ele")]
    public async Task Listar_ProcessoSemFada_OmiteSemLer()
    {
        ConvocadosDaPropostaDto lista = (await ListarAsync(Medicina)).Value!;

        lista.Convocados.Should().HaveCount(2).And.OnlyContain(c => c.SolicitouFada == null);
        await _cenario.Classificacoes.DidNotReceiveWithAnyArgs().SolicitacoesDoFadaAsync(default, default!, default!, default);
    }

    [Fact(DisplayName = "A pessoa sem a leitura do pedido do FADA é erro de programa, e a mensagem não a identifica")]
    public async Task Listar_ConvocadoSemRespostaDoFada_LancaSemIdentificar()
    {
        _cenario.ComFada(DadoDoFada);
        _cenario.Classificacoes
            .SolicitacoesDoFadaAsync(Processo, DadoDoFada, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, bool> { [SegundaInscricao] = false });

        (await FluentActions.Awaiting(() => ListarAsync(Medicina)).Should().ThrowAsync<InvalidOperationException>())
            .Which.Message.Should().Be("Há convocado na proposta sem a resposta sobre o FADA.");
    }

    [Fact(DisplayName = "Sem a permissão dos dados identificadores, nome e CPF não saem nem são lidos")]
    public async Task Listar_SemIdentificadores_OmiteSemLer()
    {
        Permitindo(ClassificacaoDeProtecao.Interno, ClassificacaoDeProtecao.Pessoal);

        ConvocadosDaPropostaDto lista = (await ListarAsync(Medicina)).Value!;

        lista.Convocados.Should().HaveCount(2).And.OnlyContain(c => c.Nome == null && c.CpfMascarado == null);
        _identificacoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A modalidade é dado interno: as três vêm a quem só consulta os convocados")]
    public async Task Listar_SoComAConsulta_TrazAsModalidades()
    {
        Permitindo(ClassificacaoDeProtecao.Interno, ClassificacaoDeProtecao.Pessoal);

        ConvocadosDaPropostaDto lista = (await ListarAsync(Medicina)).Value!;

        lista.Convocados.Select(c => (c.ModalidadeDaConvocacao!.Codigo, c.ModalidadeDaVaga!.Codigo, c.ModalidadesConcorridas!.Count))
            .Should().Equal(("LB_PPI", "LB_Q", 2), ("AC", "AC", 1));
    }

    [Fact(DisplayName = "Sem a permissão dos dados sensíveis, o pedido do FADA não sai nem é lido, e a modalidade continua a vir")]
    public async Task Listar_SemSensiveis_OmiteOFadaSemLer()
    {
        _cenario.ComFada(DadoDoFada);
        Permitindo(ClassificacaoDeProtecao.Interno, ClassificacaoDeProtecao.Pessoal, ClassificacaoDeProtecao.Identificador);

        ConvocadosDaPropostaDto lista = (await ListarAsync(Medicina)).Value!;

        lista.Convocados.Should().HaveCount(2).And.OnlyContain(c => c.SolicitouFada == null);
        lista.Convocados.Should().OnlyContain(c => c.Nome != null && c.ModalidadeDaConvocacao != null);
        await _cenario.Classificacoes.DidNotReceiveWithAnyArgs().SolicitacoesDoFadaAsync(default, default!, default!, default);
    }

    [Theory(DisplayName = "Cada inscrição do curso é registrada uma vez, com a classe mais alta que a linha mostra")]
    [InlineData(ClassificacaoDeProtecao.Pessoal, PermissaoIngresso.ConvocacoesConsultar)]
    [InlineData(ClassificacaoDeProtecao.Identificador, PermissaoIngresso.DadosIdentificadoresConsultar)]
    [InlineData(ClassificacaoDeProtecao.Sensivel, PermissaoIngresso.DadosSensiveisConsultar)]
    public async Task Listar_Permitido_RegistraAClasseMaisAlta(ClassificacaoDeProtecao maisAlta, PermissaoIngresso registrada)
    {
        _cenario.ComFada(DadoDoFada);
        Permitindo([.. Enum.GetValues<ClassificacaoDeProtecao>().Where(c => c >= ClassificacaoDeProtecao.Interno && c <= maisAlta)]);

        await ListarAsync(Medicina);

        await ConferirRegistroUnicoAsync(registrada);
    }

    [Fact(DisplayName = "No processo sem FADA, quem tem a permissão dos dados sensíveis não a exerce, e ela não é registrada")]
    public async Task Listar_ProcessoSemFada_NaoRegistraASensivel()
    {
        await ListarAsync(Medicina);

        await ConferirRegistroUnicoAsync(PermissaoIngresso.DadosIdentificadoresConsultar);
    }

    [Fact(DisplayName = "O acesso é registrado antes de ler qualquer dado das pessoas")]
    public async Task Listar_Permitido_RegistraAntesDeLer()
    {
        _cenario.ComFada(DadoDoFada);

        await ListarAsync(Medicina);

        Received.InOrder(() =>
        {
            _ = _acessos.RegistrarInscricoesExibidasAsync(
                Arg.Any<PermissionRequirement>(), Processo, Fase, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _numeros.LerAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _identificacoes.LerNomesAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _identificacoes.LerCpfsMascaradosAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _cenario.Classificacoes.SolicitacoesDoFadaAsync(
                Processo, DadoDoFada, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "O registro recusado devolve a recusa, sem ler dado algum")]
    public async Task Listar_RegistroRecusado_NaoLe()
    {
        DomainError recusa = new("Processo.NaoEncontrado", "Não encontrado.");
        Registrando(new AcessoNaFase(ResultadoDoAcesso.Negado, recusa));

        Result<ConvocadosDaPropostaDto> resultado = await ListarAsync(Medicina);

        resultado.Error.Should().Be(recusa);
        NenhumDadoFoiLido();
    }

    [Fact(DisplayName = "O registro que falha impede a leitura e a entrega")]
    public async Task Listar_RegistroFalha_NaoLe()
    {
        _acessos.RegistrarInscricoesExibidasAsync(default!, default, default, default!, default)
            .ThrowsAsyncForAnyArgs(new InvalidOperationException("registro indisponível"));

        await FluentActions.Awaiting(() => ListarAsync(Medicina)).Should().ThrowAsync<InvalidOperationException>();

        NenhumDadoFoiLido();
    }

    [Fact(DisplayName = "O curso que não está no edital é recusado antes de decidir as classes e de registrar")]
    public async Task Listar_CursoForaDoEdital_Recusa()
    {
        Result<ConvocadosDaPropostaDto> resultado = await ListarAsync(Guid.CreateVersion7());

        resultado.Error!.Code.Should().Be(ChamadaErrorCodes.CursoNaoEncontrado);
        _acessos.ReceivedCalls().Should().BeEmpty();
        NenhumDadoFoiLido();
    }

    [Fact(DisplayName = "As recusas da proposta chegam todas, antes da conferência do curso")]
    public async Task Listar_PropostaRecusada_DevolveTodas()
    {
        _cenario.SemResultado(SituacaoDoDefinitivo.SemDefinitivo);
        _cenario.ComReserva(1);

        Result<ConvocadosDaPropostaDto> resultado = await ListarAsync(Guid.CreateVersion7());

        resultado.Errors.Select(recusa => recusa.Error.Code).Should().Equal(
            ChamadaErrorCodes.ClassificacaoNaoPublicada, ChamadaErrorCodes.ListaDeEsperaIndisponivel);
        _acessos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O curso que não classificou ninguém tem a lista vazia")]
    public async Task Listar_CursoSemClassificado_Vazia()
    {
        _cenario.ComResultado(Classificacao() with { ClassificadosNasVagas = [Classificado(PrimeiraInscricao, Medicina, "AC", 1)] });

        (await ListarAsync(Engenharia)).Value!.Convocados.Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado permitido que falta é erro de programa, e a mensagem não identifica a pessoa")]
    public async Task Listar_ConvocadoSemNome_LancaSemIdentificar()
    {
        _identificacoes.LerNomesAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [SegundaInscricao] = "Kevin Carvalho" });

        (await FluentActions.Awaiting(() => ListarAsync(Medicina)).Should().ThrowAsync<InvalidOperationException>())
            .Which.Message.Should().Be("Há convocado na proposta sem o nome.");
    }

    [Fact(DisplayName = "A representação em texto da lista não traz dado de pessoa")]
    public async Task ToString_Lista_SoOTipo()
    {
        ConvocadosDaPropostaDto lista = (await ListarAsync(Medicina)).Value!;

        lista.ToString().Should().Be(nameof(ConvocadosDaPropostaDto));
        lista.Convocados[0].ToString().Should().Be(nameof(ConvocadoDaPropostaDto));
        lista.Convocados[0].ModalidadeDaVaga!.ToString().Should().Be(nameof(ModalidadeDaPropostaDto));
    }

    [Fact(DisplayName = "Cada classe que a resposta declara tem a permissão que o módulo prevê")]
    public void Porta_CadaClasse_TemASuaPermissao()
    {
        PortaDosDadosDosConvocados porta = new();

        ProtecaoDeclaradaNoDto.Pares<ConvocadoDaPropostaDto>()
            .Select(par => (par.Classificacao, porta.Requisito(par.Natureza, par.Classificacao)!.Permissao.ToString()))
            .Should().BeEquivalentTo(
            [
                (ClassificacaoDeProtecao.Interno, "ingresso:convocacoes:consultar"),
                (ClassificacaoDeProtecao.Pessoal, "ingresso:convocacoes:consultar"),
                (ClassificacaoDeProtecao.Identificador, "ingresso:dados-identificadores:consultar"),
                (ClassificacaoDeProtecao.Sensivel, "ingresso:dados-sensiveis:consultar"),
            ]);
        porta.Requisito(NaturezaDoItem.Arquivo, ClassificacaoDeProtecao.Pessoal).Should().BeNull();
    }

    private static PedidoDaProposta Pedido() => new(Processo, Fase, 1);

    private Task<Result<ConvocadosDaPropostaDto>> ListarAsync(Guid ofertaCursoId) =>
        new ConsultaDosConvocadosDaProposta(
                _cenario.Leitura(_chamadas), _acessos, new DadosDosConvocados(_numeros, _identificacoes, _cenario.Classificacoes))
            .ListarAsync(Pedido(), ofertaCursoId, CancellationToken.None);

    private void Permitindo(params ClassificacaoDeProtecao[] classes) => _permitidas = classes;

    // Como em produção, só há decisão sobre a classe que a consulta pede.
    private void DecidindoSoOQueSePede()
    {
        PortaDosDadosDosConvocados porta = new();
        _acessos.DecidirClassesAsync(default!, default!, default, default, default).ReturnsForAnyArgs(chamada =>
            new DecisoesDaProjecao(chamada.Arg<IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)>>()
                .Where(par => _permitidas.Contains(par.Classificacao))
                .ToDictionary(
                    static par => par,
                    par => DecisaoDeAcessoDeTeste.Permitida(porta.Requisito(par.Natureza, par.Classificacao)!))));
    }

    private async Task ConferirRegistroUnicoAsync(PermissaoIngresso registrada)
    {
        await _acessos.ReceivedWithAnyArgs(1).RegistrarInscricoesExibidasAsync(default!, default, default, default!, default);
        await _acessos.Received(1).RegistrarInscricoesExibidasAsync(
            registrada.Requisito, Processo, Fase,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { SegundaInscricao, PrimeiraInscricao })),
            Arg.Any<CancellationToken>());
    }

    private void Registrando(AcessoNaFase acesso) =>
        _acessos.RegistrarInscricoesExibidasAsync(default!, default, default, default!, default).ReturnsForAnyArgs(acesso);

    private void ComOsDadosDasPessoas()
    {
        _numeros.LerAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [PrimeiraInscricao] = "000901", [SegundaInscricao] = "000902" });
        _identificacoes.LerNomesAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [PrimeiraInscricao] = "Ariel Drumond", [SegundaInscricao] = "Kevin Carvalho" });
        _identificacoes.LerCpfsMascaradosAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [PrimeiraInscricao] = "***.111.111-**", [SegundaInscricao] = "***.222.222-**" });
        _cenario.Classificacoes
            .ModalidadesConcorridasAsync(Processo, Medicina, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, IReadOnlyList<string>> { [PrimeiraInscricao] = ["AC"], [SegundaInscricao] = ["AC", "LB_PPI"] });
        _cenario.Classificacoes
            .SolicitacoesDoFadaAsync(Processo, DadoDoFada, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, bool> { [PrimeiraInscricao] = true, [SegundaInscricao] = false });
    }

    private void NenhumDadoFoiLido()
    {
        _numeros.ReceivedCalls().Should().BeEmpty();
        _identificacoes.ReceivedCalls().Should().BeEmpty();
        _ = _cenario.Classificacoes.DidNotReceiveWithAnyArgs().ModalidadesConcorridasAsync(default, default, default!, default);
        _ = _cenario.Classificacoes.DidNotReceiveWithAnyArgs().SolicitacoesDoFadaAsync(default, default!, default!, default);
    }
}
