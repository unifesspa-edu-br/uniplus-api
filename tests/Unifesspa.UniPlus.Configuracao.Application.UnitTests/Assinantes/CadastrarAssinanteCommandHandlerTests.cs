namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes.CenarioDeAssinantes;

/// <summary>O cadastro de quem pode assinar: recusas somadas por família, CPF repetido sem dado de quem consta e convite sem dado pessoal.</summary>
public sealed class CadastrarAssinanteCommandHandlerTests
{
    private readonly CenarioDeAssinantes _cenario = new();

    [Fact(DisplayName = "Declaração inválida em todas as famílias soma as recusas na ordem nome, CPF, e-mail, telefone e unidade")]
    public async Task Handle_TudoInvalido_SomaAsRecusasNaOrdemDasFamilias()
    {
        CadastrarAssinanteCommand comando = new(Guid.CreateVersion7(), " ", "123", "sem-arroba", "1");

        (Result<AssinanteDto> resposta, _) = await ExecutarAsync(comando);

        resposta.Errors.Select(erro => erro.Field).Should().Equal("nome", "cpf", "email", "telefone", "unidadeId");
        await _cenario.Repositorio.DidNotReceive().ExisteCpfAsync(Arg.Any<Cpf>(), Arg.Any<CancellationToken>());
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "Unidade inativa recusa o cadastro sem conferir CPF repetido")]
    public async Task Handle_UnidadeInativa_RecusaSemConferirOCpf()
    {
        CadastrarAssinanteCommand comando = Valido() with { UnidadeId = Guid.CreateVersion7() };

        (Result<AssinanteDto> resposta, _) = await ExecutarAsync(comando);

        resposta.Errors.Should().ContainSingle().Which.Field.Should().Be("unidadeId");
        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.UnidadeNaoAtiva);
        await _cenario.Repositorio.DidNotReceive().ExisteCpfAsync(Arg.Any<Cpf>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "CPF repetido em pedido válido responde 409 sem nenhum dado de quem consta")]
    public async Task Handle_CpfRepetido_RecusaSemDadoDeQuemConsta()
    {
        _cenario.Repositorio.ExisteCpfAsync(Arg.Any<Cpf>(), Arg.Any<CancellationToken>()).Returns(true);

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await ExecutarAsync(Valido());

        resposta.Errors.Should().ContainSingle();
        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.CpfJaCadastrado);
        resposta.Errors[0].Field.Should().BeNull();
        resposta.Errors[0].Error.Message.Should().NotContainAny(NomeDaPessoa, CpfDaPessoa, _cenario.UnidadeDeOrigem.Nome);
        mensagens.Should().BeEmpty();
        await _cenario.Repositorio.DidNotReceive().AdicionarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Cadastro válido grava, devolve CPF mascarado sem contatos e envia o convite")]
    public async Task Handle_PedidoValido_GravaEEnviaOConvite()
    {
        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await ExecutarAsync(Valido());

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        resposta.Value.Should().NotBeNull();
        resposta.Value.CpfMascarado.Should().Be("***.982.247-**");
        resposta.Value.AceiteVigente.Should().BeFalse();
        mensagens.Should().ContainSingle().Which.Should().BeOfType<EntregarEmail>()
            .Which.Finalidade.Should().Be("assinantes.convite-de-aceite");
        await _cenario.Repositorio.Received(1).AdicionarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A resposta do cadastro não carrega e-mail, telefone nem o CPF inteiro")]
    public async Task Handle_PedidoValido_RespostaSemDadoPessoalAlemDoCpfMascarado()
    {
        (Result<AssinanteDto> resposta, _) = await ExecutarAsync(Valido());

        string json = JsonSerializer.Serialize(resposta.Value);

        json.Should().NotContainAny(EmailDaPessoa, TelefoneDaPessoa, CpfDaPessoa);
    }

    [Fact(DisplayName = "O e-mail do convite traz a unidade e o endereço com a referência no fragmento, sem CPF nem telefone")]
    public async Task Handle_PedidoValido_ConviteSemCpfNemTelefone()
    {
        await ExecutarAsync(Valido());

        EnviarEmail aviso = _cenario.Registro.Emails.Should().ContainSingle().Subject;
        aviso.Destinatario.Should().Be(EmailDaPessoa);
        aviso.CorpoTexto.Should().Contain(_cenario.UnidadeDeOrigem.Nome).And.Contain($"{EnderecoDoConvite}#referencia=");
        aviso.CorpoHtml.Should().Contain(_cenario.UnidadeDeOrigem.Nome);
        string conteudo = aviso.Assunto + aviso.CorpoTexto + aviso.CorpoHtml;
        conteudo.Should().NotContainAny(CpfDaPessoa, "982.247", "99999-0000", "94999990000", TelefoneDaPessoa, NomeDaPessoa);
    }

    [Fact(DisplayName = "Nome de unidade com marcação é codificado no corpo em HTML do convite")]
    public void Montar_UnidadeComMarcacao_CodificaOCorpoEmHtml()
    {
        Email destinatario = Email.Criar(EmailDaPessoa).Value ?? throw new InvalidOperationException("E-mail de teste inválido.");

        EnviarEmail aviso = AvisosDoConviteDeAssinante.Montar(Guid.CreateVersion7(), destinatario, "Unidade <b>X</b>", "https://x.exemplo.test#referencia=1");

        aviso.CorpoHtml.Should().Contain("Unidade &lt;b&gt;X&lt;/b&gt;").And.NotContain("<b>");
    }

    [Fact(DisplayName = "O convite pede que a pessoa entre no Uni+ com a conta dela, no texto simples e no HTML")]
    public void Montar_Convite_PedeAContaDoUniPlusNasDuasVersoes()
    {
        const string instrucao = "Para confirmar o aceite desse papel, abra o endereço abaixo e entre no Uni+ com a sua conta:";
        Email destinatario = Email.Criar(EmailDaPessoa).Value ?? throw new InvalidOperationException("E-mail de teste inválido.");

        EnviarEmail aviso = AvisosDoConviteDeAssinante.Montar(Guid.CreateVersion7(), destinatario, "Unidade fictícia", "https://x.exemplo.test#referencia=1");

        aviso.CorpoTexto.Should().Contain($"{instrucao}\nhttps://x.exemplo.test#referencia=1");
        aviso.CorpoHtml.Should().Contain($"<p>{instrucao}</p>");
    }

    [Fact(DisplayName = "Violação da unicidade do CPF na gravação vira CPF já cadastrado e descarta a gravação")]
    public async Task Handle_CorridaDeCpf_RecusaPelaRestricaoSemSoltarAExcecao()
    {
        _cenario.UnitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<int>(
            ViolacaoDeUnicidade(RestricoesDoBanco.CadastroDeAssinantesCpfAtivos)));

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await ExecutarAsync(Valido());

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.CpfJaCadastrado);
        mensagens.Should().BeEmpty();
        _cenario.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Conflito de concorrência na gravação do cadastro com chave de idempotência vira recusa e descarta a gravação")]
    public async Task Handle_ConflitoDeConcorrencia_RecusaEDescarta()
    {
        _cenario.UnitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<int>(new DbUpdateConcurrencyException()));

        (Result<AssinanteDto> resposta, _) = await ExecutarAsync(Valido());

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.ConflitoDeConcorrencia);
        _cenario.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private static DbUpdateException ViolacaoDeUnicidade(string restricao) =>
        new("violação sintética de teste", new PostgresException("violação sintética de teste", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: restricao));

    private CadastrarAssinanteCommand Valido() =>
        new(_cenario.UnidadeDeOrigem.Id, NomeDaPessoa, CpfDaPessoa, EmailDaPessoa, TelefoneDaPessoa);

    private Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> ExecutarAsync(CadastrarAssinanteCommand comando) =>
        CadastrarAssinanteCommandHandler.Handle(comando, _cenario.Repositorio, _cenario.Convite, _cenario.UnitOfWork, CancellationToken.None);
}
