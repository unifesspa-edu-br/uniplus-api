namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConsultaDosConvocadosTests
{
    private static readonly DateTimeOffset Agora = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Fase = Guid.CreateVersion7();
    private static readonly Guid Chamada = Guid.CreateVersion7();
    private static readonly ChaveLocal Chave = ChaveLocal.Criar("habilitacao").Value;
    private static readonly ConvocadoDaChamada Convocado = new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = Guid.CreateVersion7(),
        ModalidadeCodigo = "LB_PPI",
        ModalidadeNome = "Cota PPI",
        Posicao = 1,
        Situacao = StatusConvocacao.Pendente,
        Tipo = TipoDaConvocacao.Vaga,
    };

    private readonly IFaseNaVersaoVigente _fases = Substitute.For<IFaseNaVersaoVigente>();
    private readonly IChamadasDaFaseReader _leitor = Substitute.For<IChamadasDaFaseReader>();
    private readonly INumerosDasInscricoes _numeros = Substitute.For<INumerosDasInscricoes>();
    private readonly IVinculoDosConvocados _vinculos = Substitute.For<IVinculoDosConvocados>();
    private readonly IAcessoNaFaseDoProcesso _acessos = Substitute.For<IAcessoNaFaseDoProcesso>();

    public ConsultaDosConvocadosTests()
    {
        _fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>()).Returns(Result<FaseNaVersaoVigente>.Success(
            new FaseNaVersaoVigente(Chave, true, Guid.CreateVersion7(), [], null, false)));
        _leitor.ObterAsync(Chamada, Processo, Chave, Arg.Any<CancellationToken>())
            .Returns(new ResumoDaChamada(Chamada, 1, Agora, Agora.AddDays(1), Agora.AddDays(5), 1));
        _leitor.ListarConvocadosAsync(Chamada, null, null, 20, PaginationDirection.Next, Arg.Any<CancellationToken>())
            .Returns(new PaginaDeConvocados([Convocado], null, null));
        _numeros.LerAsync(Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [Convocado.InscricaoId] = "000901" });
        ComVinculo(Result<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>>.Success(
            new Dictionary<Guid, SituacaoDoVinculoAtivo> { [Convocado.InscricaoId] = SituacaoDoVinculoAtivo.Pendente }));
        _acessos.Permitindo(ClassificacaoDeProtecao.Interno, ClassificacaoDeProtecao.Pessoal);
        Registrando(new AcessoNaFase(ResultadoDoAcesso.Permitido, null));
    }

    [Fact(DisplayName = "Entrega o número da inscrição e registra o acesso à inscrição exibida")]
    public async Task Listar_Permitido_RegistraEEntrega()
    {
        Result<PaginaDeConvocacoesDto> resultado = await ListarAsync(Chamada);

        resultado.Value!.Itens.Should().ContainSingle().Which.NumeroInscricao.Should().Be("000901");
        await _acessos.Received(1).RegistrarInscricoesExibidasAsync(
            PermissaoIngresso.ConvocacoesConsultar.Requisito, Processo, Fase,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { Convocado.InscricaoId })),
            Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A modalidade é dado interno: vem a quem consulta os convocados, e o registro guarda essa permissão")]
    public async Task Listar_SoComAConsulta_TrazModalidadeERegistraConsulta()
    {
        ConvocacaoDaChamadaDto item = (await ListarAsync(Chamada)).Value!.Itens.Single();

        (item.ModalidadeCodigo, item.ModalidadeNome).Should().Be(("LB_PPI", "Cota PPI"));
        (item.NumeroInscricao, item.Posicao, item.Situacao.Codigo).Should().Be(("000901", 1, "PENDENTE"));
        await ConferirRegistroUnicoAsync(PermissaoIngresso.ConvocacoesConsultar);
    }

    [Fact(DisplayName = "As classes pedidas são as que a linha declara, na fase consultada")]
    public async Task Listar_Permitido_DecideAsClassesDaLinha()
    {
        await ListarAsync(Chamada);

        await _acessos.Received(1).DecidirClassesAsync(
            Arg.Any<PortaDosDadosDosConvocados>(),
            Arg.Is<IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)>>(
                pares => pares.Select(static par => par.Classificacao).Order()
                    .SequenceEqual(new[] { ClassificacaoDeProtecao.Interno, ClassificacaoDeProtecao.Pessoal }.Order())),
            Processo, Fase, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O vínculo ainda não verificado sai como não verificado, lido depois do registro do acesso")]
    public async Task Listar_ComOPessoal_TrazOVinculoDepoisDoRegistro()
    {
        ConvocacaoDaChamadaDto item = (await ListarAsync(Chamada)).Value!.Itens.Single();

        (item.VinculoAtivo!.Codigo, item.VinculoAtivo.Rotulo).Should().Be(("PENDENTE", "Ainda não verificado"));
        Received.InOrder(() =>
        {
            _ = _acessos.RegistrarInscricoesExibidasAsync(Arg.Any<PermissionRequirement>(), Processo, Fase, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _vinculos.LerAsync(Processo, Chamada, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
        await ConferirRegistroUnicoAsync(PermissaoIngresso.ConvocacoesConsultar);
    }

    [Fact(DisplayName = "Sem a permissão do dado pessoal, o vínculo não é lido e a linha sai sem ele")]
    public async Task Listar_SemOPessoal_NaoLeOVinculo()
    {
        _acessos.Permitindo(ClassificacaoDeProtecao.Interno);

        (await ListarAsync(Chamada)).Value!.Itens.Single().VinculoAtivo.Should().BeNull();

        _vinculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A versão do edital que não pode ser lida é falha da consulta, e não falta de vínculo")]
    public async Task Listar_VinculoIlegivel_Falha()
    {
        DomainError ilegivel = new("Versao.Ilegivel", "A versão não pôde ser lida.");
        ComVinculo(Result<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>>.Failure(ilegivel));

        (await ListarAsync(Chamada)).Error.Should().Be(ilegivel);
    }

    [Fact(DisplayName = "O convocado que a leitura do vínculo não devolve é erro de programa, e não campo em branco")]
    public async Task Listar_VinculoSemOConvocado_Lanca()
    {
        ComVinculo(Result<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>>.Success(new Dictionary<Guid, SituacaoDoVinculoAtivo>()));

        Func<Task> listar = () => ListarAsync(Chamada);

        await listar.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Theory(DisplayName = "Cada classe de dado do convocado tem a permissão que o módulo prevê")]
    [InlineData(ClassificacaoDeProtecao.Interno, "ingresso:convocacoes:consultar")]
    [InlineData(ClassificacaoDeProtecao.Pessoal, "ingresso:convocacoes:consultar")]
    [InlineData(ClassificacaoDeProtecao.Identificador, "ingresso:dados-identificadores:consultar")]
    [InlineData(ClassificacaoDeProtecao.Sensivel, "ingresso:dados-sensiveis:consultar")]
    public void Porta_CadaClasse_TemASuaPermissao(ClassificacaoDeProtecao classe, string permissao)
    {
        PortaDosDadosDosConvocados porta = new();

        porta.Requisito(NaturezaDoItem.Dado, classe)!.Permissao.ToString().Should().Be(permissao);
        porta.Requisito(NaturezaDoItem.Arquivo, classe).Should().BeNull();
    }

    [Fact(DisplayName = "A representação em texto da convocação não traz a modalidade")]
    public async Task ToString_Convocacao_SoOTipo()
    {
        _acessos.Permitindo(ClassificacaoDeProtecao.Interno);

        (await ListarAsync(Chamada)).Value!.Itens.Single().ToString().Should().Be(nameof(ConvocacaoDaChamadaDto));
    }

    [Fact(DisplayName = "A permissão que não vale mais no registro recusa sem entregar convocado")]
    public async Task Listar_RegistroRecusado_NaoEntrega()
    {
        Registrando(new AcessoNaFase(ResultadoDoAcesso.Negado, new DomainError("ProcessoSeletivo.NaoEncontrado", "Não encontrado.")));

        Result<PaginaDeConvocacoesDto> resultado = await ListarAsync(Chamada);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        _vinculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O registro que não se grava interrompe a consulta")]
    public async Task Listar_RegistroFalha_Lanca()
    {
        _acessos.RegistrarInscricoesExibidasAsync(default!, default, default, default!, default)
            .ReturnsForAnyArgs<Task<AcessoNaFase>>(_ => throw new InvalidOperationException("registro fora"));

        Func<Task> listar = () => ListarAsync(Chamada);

        await listar.Should().ThrowAsync<InvalidOperationException>().WithMessage("registro fora");
        _vinculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A chamada que a fase não tem é recusada antes de ler qualquer convocado")]
    public async Task Listar_ChamadaDeOutraFase_NaoLeConvocados()
    {
        Result<PaginaDeConvocacoesDto> resultado = await ListarAsync(Guid.CreateVersion7());

        resultado.Error!.Code.Should().Be(ChamadaErrorCodes.NaoEncontrada);
        await _leitor.DidNotReceiveWithAnyArgs().ListarConvocadosAsync(default, default, default, default, default, default);
        _numeros.ReceivedCalls().Should().BeEmpty();
        _acessos.ReceivedCalls().Should().BeEmpty();
    }

    private void ComVinculo(Result<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>> lidos) =>
        _vinculos.LerAsync(default, default, default!, default).ReturnsForAnyArgs(lidos);

    private async Task ConferirRegistroUnicoAsync(PermissaoIngresso registrada)
    {
        await _acessos.ReceivedWithAnyArgs(1).RegistrarInscricoesExibidasAsync(default!, default, default, default!, default);
        await _acessos.Received(1).RegistrarInscricoesExibidasAsync(
            registrada.Requisito, Processo, Fase,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { Convocado.InscricaoId })),
            Arg.Any<CancellationToken>());
    }

    private void Registrando(AcessoNaFase acesso) => _acessos
        .RegistrarInscricoesExibidasAsync(default!, default, default, default!, default)
        .ReturnsForAnyArgs(acesso);

    private Task<Result<PaginaDeConvocacoesDto>> ListarAsync(Guid chamadaId) =>
        new ConsultaDosConvocados(
                new ConsultaDasChamadas(_fases, _leitor, new FakeTimeProvider(Agora)), _leitor, _numeros, _vinculos, _acessos)
            .ListarAsync(
                new ListarConvocacoesDaChamadaQuery(Processo, Fase, chamadaId, null, null, 20, PaginationDirection.Next),
                CancellationToken.None);
}
