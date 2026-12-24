namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDoResultadoDaChamada;

/// <summary>Quem recebe cada dado das pessoas do resultado, o que fica registrado e o que não chega a ser lido.</summary>
public sealed class PessoasDoResultadoPreliminarTests
{
    private readonly CenarioDasPessoasDoResultado _cenario = new();
    private readonly BancaRequerida _documental = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental);
    private readonly FaseCronograma _habilitacao;
    private readonly ChamadaPublicadaView _chamada;

    public PessoasDoResultadoPreliminarTests()
    {
        _habilitacao = FaseComBancas(_documental);
        _chamada = _cenario.Chamadas.Chamar(_cenario.Chamadas.Publicar(
            new(_habilitacao) { Formularios = [FormularioComFim(_habilitacao, FimDoEnvio)] }));
    }

    [Fact(DisplayName = "Com as duas permissões, cada pessoa sai uma vez, na ordem do número, com o número, a participação e as análises")]
    public async Task Listar_ComTodasAsPermissoes_TrazTudo()
    {
        ConvocacaoView primeira = _cenario.QueEnviou(_chamada);
        ConvocacaoView segunda = _cenario.QueEnviou(_chamada);
        _cenario.Chamadas.Convocar(_chamada, segunda.InscricaoId);

        PaginaDePessoasDoResultadoDto pagina = await ListarAsync();

        pagina.Itens.Select(static pessoa => pessoa.NumeroInscricao).Should().Equal(
            new[] { primeira, segunda }.Select(static pessoa => CenarioDasPessoasDoResultado.Numero(pessoa.InscricaoId)).Order(StringComparer.Ordinal));
        pagina.Itens.Should().OnlyContain(static pessoa => pessoa.Participacao != null && pessoa.Analises != null);
    }

    [Fact(DisplayName = "Cada pessoa exibida tem um registro, com a permissão do dado sensível, na unidade da fase")]
    public async Task Listar_ComDadoSensivel_RegistraCadaPessoa()
    {
        Guid[] pessoas = [_cenario.QueEnviou(_chamada).InscricaoId, _cenario.QueEnviou(_chamada).InscricaoId];

        await ListarAsync();

        await ConferirRegistroAsync(PermissaoSelecao.DadosSensiveisConsultar, pessoas);
    }

    [Fact(DisplayName = "Só com a permissão de dado sensível, o número não vem, nem nulo")]
    public async Task Listar_SoDadoSensivel_SemONumero()
    {
        ComParecer();
        _cenario.Permissoes.Remove(PermissaoSelecao.DadosInternosConsultar);

        Campos(await ListarAsync()).Should().BeEquivalentTo("participacao", "analises");
    }

    [Theory(DisplayName = "Sem a permissão de dado sensível a consulta é recusada, a recusa fica registrada e nada é lido")]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    public async Task Listar_SemDadoSensivel_Recusa(ResultadoDoAcesso resultado)
    {
        ComParecer();
        _cenario.Permissoes.Remove(PermissaoSelecao.DadosSensiveisConsultar);
        _cenario.SemPermissao = resultado;

        Result<PaginaDePessoasDoResultadoDto> recusa = await _cenario.ListarAsync(_habilitacao, _chamada);

        recusa.IsFailure.Should().BeTrue();
        (recusa.Error == ResultadoDaChamadaErrors.NaoEncontrado()).Should().Be(resultado == ResultadoDoAcesso.Negado);
        await _cenario.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        await ConferirQueNadaSensivelFoiLidoAsync();
    }

    [Fact(DisplayName = "Se o registro do acesso não se grava, nada é entregue e nenhum dado sensível é lido")]
    public async Task Listar_RegistroIndisponivel_NaoLeNada()
    {
        ComParecer();
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ThrowsAsyncForAnyArgs(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("registro fora")));

        await FluentActions.Awaiting(() => _cenario.ListarAsync(_habilitacao, _chamada)).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        await ConferirQueNadaSensivelFoiLidoAsync();
    }

    [Fact(DisplayName = "O resultado que não existe na chamada dá a recusa única, sem registrar pessoa")]
    public async Task Listar_ProdutoInexistente_NaoEncontrado()
    {
        ComParecer();

        (await _cenario.ListarAsync(_habilitacao, _chamada, Guid.CreateVersion7())).Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());

        _cenario.Verificador.ReceivedCalls().Should().BeEmpty();
    }

    private ConvocacaoView ComParecer()
    {
        ConvocacaoView pessoa = _cenario.QueEnviou(_chamada);
        _cenario.Concluir(pessoa, _documental.Id, deferida: true);
        return pessoa;
    }

    private async Task<PaginaDePessoasDoResultadoDto> ListarAsync()
    {
        Result<PaginaDePessoasDoResultadoDto> resultado = await _cenario.ListarAsync(_habilitacao, _chamada);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private static IEnumerable<string> Campos(PaginaDePessoasDoResultadoDto pagina) =>
        JsonSerializer.SerializeToElement(pagina.Itens.Should().ContainSingle().Subject, JsonSerializerOptions.Web)
            .EnumerateObject().Select(static campo => campo.Name);

    private Task ConferirRegistroAsync(PermissaoSelecao permissao, params Guid[] pessoas)
    {
        PermissionRequirement requisito = permissao.Requisito;
        return _cenario.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(decisao => decisao.Requisito == requisito), ResourceTiposSelecao.Inscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Order().SequenceEqual(pessoas.Order())), true, Arg.Any<CancellationToken>());
    }

    private async Task ConferirQueNadaSensivelFoiLidoAsync()
    {
        _cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
        await _cenario.Chamadas.Avaliacoes.DidNotReceiveWithAnyArgs().ListarDasInscricoesAsync(default!, default!, default);
        await _cenario.Chamadas.Avaliacoes.DidNotReceiveWithAnyArgs().ListarPareceresAsync(default!, default);
        await _cenario.Chamadas.Envios.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
    }
}
