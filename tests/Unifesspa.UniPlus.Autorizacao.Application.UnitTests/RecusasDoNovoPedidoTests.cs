namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A criação do pedido confere tudo o que o dado aceito permite e devolve as recusas juntas, na ordem: perfil, escopo,
/// justificativa, validade, beneficiário, unidade, termo, papéis incompatíveis e pedido duplicado (ADR-0125).
/// </summary>
public sealed class RecusasDoNovoPedidoTests
{
    private const string JustificativaCurta = "curta";

    private static readonly Guid Unidade = Guid.Parse("5d0c7a52-3b1e-4f55-9a07-0c3f6a1e9b10");

    private readonly CenarioDoNovoPedido _cenario = new();

    [Fact(DisplayName = "Perfil inexistente, justificativa curta, validade vencida e e-mail não institucional saem juntos, o perfil primeiro")]
    public async Task PerfilInexistente_SomaAsRecusasQueNaoDependemDele()
    {
        CriarPedidoDeConcessaoCommand comando = new(
            "leandro@gmail.com", Guid.Parse("9a1c4f20-7e63-4d18-b2a5-3f0e8c6d1b77"), null, JustificativaCurta, ApoioDoPedido.Agora.AddDays(-1));

        Result<NovoPedido> resultado = await Conferir(comando);

        Resumo(resultado).Should().Equal(
            ("perfilId", PerfilErrorCodes.NaoEncontrado),
            ("justificativa", PedidoErrorCodes.JustificativaInvalida),
            ("validaAteSugerida", PedidoErrorCodes.ValidadeInvalida),
            ("beneficiarioEmail", PedidoErrorCodes.BeneficiarioInvalido));
        await _cenario.Pedidos.DidNotReceiveWithAnyArgs().ExisteAtivoIgualAsync(default!, default, default, default);
    }

    [Fact(DisplayName = "Sem perfil e com unidade inexistente, a recusa do perfil vem antes da recusa da unidade")]
    public async Task SemPerfil_ConfereAUnidade()
    {
        CriarPedidoDeConcessaoCommand comando = new(null, null, Unidade, ApoioDoPedido.Justificativa);

        Result<NovoPedido> resultado = await Conferir(comando);

        Resumo(resultado).Should().Equal(
            ("perfilId", CodigosDeValidacao.Obrigatorio),
            ("unidadeId", PedidoErrorCodes.UnidadeInexistente));
    }

    [Fact(DisplayName = "O pedido ativo igual, sozinho, é recusado com o próprio código e sem campo")]
    public async Task PedidoDuplicado_Sozinho_TemOProprioCodigo()
    {
        Perfil perfil = ApoioDoPedido.PerfilComum();
        _cenario.ComPerfil(perfil).ComUnidade(Unidade).ComPedidoAtivoIgual();

        Result<NovoPedido> resultado = await Conferir(ParaLeandro(perfil, ApoioDoPedido.Justificativa));

        Resumo(resultado).Should().Equal(((string?)null, PedidoErrorCodes.PedidoDuplicado));
        await _cenario.Pedidos.Received(1).ExisteAtivoIgualAsync(ApoioDoPedido.Leandro.Email!, perfil.Id, Unidade, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A mensagem do pedido ativo igual diz o perfil e a unidade pelo nome e não traz o e-mail do beneficiário")]
    public async Task PedidoDuplicado_Mensagem_NomeiaPerfilEUnidadeSemEmail()
    {
        Perfil perfil = ApoioDoPedido.PerfilComum();
        _cenario.ComPerfil(perfil).ComUnidade(Unidade).ComPedidoAtivoIgual();

        Result<NovoPedido> resultado = await Conferir(ParaLeandro(perfil, ApoioDoPedido.Justificativa));

        string mensagem = resultado.Errors.Single().Error.Message;
        mensagem.Should().Contain(perfil.Nome).And.Contain("Centro de Processos Seletivos").And.NotContain(ApoioDoPedido.Leandro.Email!);
    }

    [Fact(DisplayName = "O pedido ativo igual, junto de outra recusa, entra na lista por último")]
    public async Task PedidoDuplicado_ComOutraRecusa_EntraPorUltimo()
    {
        Perfil perfil = ApoioDoPedido.PerfilComum();
        _cenario.ComPerfil(perfil).ComUnidade(Unidade).ComPedidoAtivoIgual();

        Result<NovoPedido> resultado = await Conferir(ParaLeandro(perfil, JustificativaCurta));

        Resumo(resultado).Should().Equal(
            ("justificativa", PedidoErrorCodes.JustificativaInvalida),
            ((string?)null, PedidoErrorCodes.PedidoDuplicado));
    }

    [Fact(DisplayName = "O pedido ativo igual não é conferido quando a unidade do escopo não existe")]
    public async Task PedidoDuplicado_UnidadeInexistente_NaoEhConferido()
    {
        Perfil perfil = ApoioDoPedido.PerfilComum();
        _cenario.ComPerfil(perfil).ComPedidoAtivoIgual();

        Result<NovoPedido> resultado = await Conferir(ParaLeandro(perfil, ApoioDoPedido.Justificativa));

        Resumo(resultado).Should().Equal(("unidadeId", PedidoErrorCodes.UnidadeInexistente));
        await _cenario.Pedidos.DidNotReceiveWithAnyArgs().ExisteAtivoIgualAsync(default!, default, default, default);
    }

    [Fact(DisplayName = "O pedido ativo igual não é conferido quando o e-mail do beneficiário foi recusado")]
    public async Task PedidoDuplicado_EmailRecusado_NaoEhConferido()
    {
        Perfil perfil = ApoioDoPedido.PerfilComum();
        _cenario.ComPerfil(perfil).ComUnidade(Unidade).ComPedidoAtivoIgual();

        Result<NovoPedido> resultado = await Conferir(ParaLeandro(perfil, ApoioDoPedido.Justificativa) with { BeneficiarioEmail = "leandro@gmail.com" });

        Resumo(resultado).Should().Equal(("beneficiarioEmail", PedidoErrorCodes.BeneficiarioInvalido));
        await _cenario.Pedidos.DidNotReceiveWithAnyArgs().ExisteAtivoIgualAsync(default!, default, default, default);
    }

    [Fact(DisplayName = "Todas as conferências juntas: justificativa, validade, termo, papéis incompatíveis e pedido duplicado, nesta ordem")]
    public async Task SequenciaCompleta_SaiNaOrdem()
    {
        Perfil perfil = Perfil.DaCargaInicial(TipoDeGovernanca.GestorDeAcessos);
        _cenario.ComPerfil(perfil).ComPapelIncompativel().ComPedidoAtivoIgual();
        _cenario.Termos.ObterVigenteSobTravaCompartilhadaAsync(Arg.Any<CancellationToken>()).Returns(TermosDeTeste.Publicada());
        CriarPedidoDeConcessaoCommand comando = new(
            null, perfil.Id, null, JustificativaCurta, ApoioDoPedido.Agora.AddDays(30), TermoVersaoApresentadaId: Guid.Parse("c4b2e8a1-6d37-4a90-8f15-2e7b9d0a4c63"));

        Result<NovoPedido> resultado = await Conferir(comando);

        Resumo(resultado).Should().Equal(
            ("justificativa", PedidoErrorCodes.JustificativaInvalida),
            ("validaAteSugerida", PedidoErrorCodes.ValidadeInvalida),
            ((string?)null, PedidoErrorCodes.TermoDivergente),
            ((string?)null, PedidoErrorCodes.PapeisIncompativeis),
            ((string?)null, PedidoErrorCodes.PedidoDuplicado));
    }

    [Fact(DisplayName = "Perfil que não aceita pedido soma a recusa dele às da justificativa, sem conferir o termo nem os papéis")]
    public async Task PerfilInativo_NaoConfereTermoNemPapeis()
    {
        Perfil perfil = ApoioDoPedido.PerfilComum();
        PerfisDeTeste.Desativar(perfil, ApoioDoPedido.Catalogo).IsSuccess.Should().BeTrue();
        _cenario.ComPerfil(perfil).ComUnidade(Unidade).ComPapelIncompativel();
        CriarPedidoDeConcessaoCommand comando = new(
            null, perfil.Id, Unidade, JustificativaCurta, TermoVersaoApresentadaId: Guid.Parse("c4b2e8a1-6d37-4a90-8f15-2e7b9d0a4c63"));

        Result<NovoPedido> resultado = await Conferir(comando);

        Resumo(resultado).Should().Equal(
            ("perfilId", PedidoErrorCodes.PerfilInativo),
            ("justificativa", PedidoErrorCodes.JustificativaInvalida));
        await _cenario.Papeis.DidNotReceiveWithAnyArgs().TemPapelIncompativelAsync(default!, default, default, default);
    }

    [Fact(DisplayName = "O pedido sem recusa é criado depois de conferir o pedido ativo igual no escopo da instituição")]
    public async Task SemRecusa_CriaOPedido()
    {
        Perfil perfil = Perfil.DaCargaInicial(TipoDeGovernanca.GestorDeAcessos);
        _cenario.ComPerfil(perfil);
        VersaoDoTermoDeConfidencialidade vigente = TermosDeTeste.Publicada();
        _cenario.Termos.ObterVigenteSobTravaCompartilhadaAsync(Arg.Any<CancellationToken>()).Returns(vigente);

        Result<NovoPedido> resultado = await Conferir(
            new(ApoioDoPedido.Leandro.Email, perfil.Id, null, ApoioDoPedido.Justificativa, TermoVersaoApresentadaId: vigente.Id));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Pedido.Termo!.VersaoId.Should().Be(vigente.Id);
        await _cenario.Pedidos.Received(1).ExisteAtivoIgualAsync(ApoioDoPedido.Leandro.Email!, perfil.Id, null, Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "A justificativa omitida ou nula na requisição é recusada como inválida")]
    [InlineData(null)]
    [InlineData("")]
    public async Task JustificativaOmitida_EhRecusada(string? justificativa)
    {
        Perfil perfil = ApoioDoPedido.PerfilComum();
        _cenario.ComPerfil(perfil).ComUnidade(Unidade);

        Result<NovoPedido> resultado = await Conferir(ParaLeandro(perfil, justificativa));

        Resumo(resultado).Should().Equal(("justificativa", PedidoErrorCodes.JustificativaInvalida));
    }

    private static CriarPedidoDeConcessaoCommand ParaLeandro(Perfil perfil, string? justificativa) =>
        new(ApoioDoPedido.Leandro.Email, perfil.Id, Unidade, justificativa);

    private Task<Result<NovoPedido>> Conferir(CriarPedidoDeConcessaoCommand comando) =>
        _cenario.Conferencia().ConferirAsync(comando, ApoioDoPedido.Betina, CancellationToken.None);

    private static (string? Campo, string Codigo)[] Resumo(Result<NovoPedido> resultado) =>
        [.. resultado.Errors.Select(e => (e.Field, e.Error.Code))];
}
