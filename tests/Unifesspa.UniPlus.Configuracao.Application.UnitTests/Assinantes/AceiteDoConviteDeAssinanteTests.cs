namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes.CenarioDeAssinantes;

/// <summary>
/// A consulta e a confirmação do aceite pela própria pessoa: toda causa de convite indisponível dá a mesma resposta, e só
/// quem passa por elas recebe a recusa de revisão divergente.
/// </summary>
public sealed class AceiteDoConviteDeAssinanteTests
{
    private const string OutroCpf = "11144477735";
    private readonly CenarioDeAssinantes _cenario = new();
    private readonly TimeProvider _relogio = TimeProvider.System;

    [Fact(DisplayName = "CPF diferente, referência desconhecida, cadastro inativo, aceite sem pendência e conta diferente dão a mesma resposta na confirmação")]
    public async Task Confirmar_CausasDeIndisponibilidade_DaoAMesmaResposta()
    {
        ConfirmarAceiteDeAssinanteCommand[] tentativas = TentativasDeConviteIndisponivel();

        Result[] respostas = [.. await Task.WhenAll(tentativas.Select(ConfirmarAsync))];

        respostas.Should().OnlyContain(resposta => resposta.IsFailure);
        respostas.Select(resposta => resposta.Errors).Should().AllBeEquivalentTo(respostas[0].Errors);
        respostas[0].Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.ConviteIndisponivel);
        respostas[0].Errors.Should().ContainSingle().Which.Field.Should().BeNull();
    }

    [Fact(DisplayName = "A consulta dá a mesma resposta das causas de indisponibilidade e não lê a unidade quando nada casa")]
    public async Task Consultar_CausasDeIndisponibilidade_DaoAMesmaResposta()
    {
        ConsultarConviteDeAssinanteQuery[] consultas =
        [
            Consulta(Pendente()) with { CpfDaConta = OutroCpf },
            Consulta(Pendente()) with { Referencia = Guid.CreateVersion7() },
            Consulta(Inativa()),
            Consulta(Vigente()),
            Consulta(PendenteDeOutraConta()) with { CodigoDaConta = "conta-outra" },
        ];

        Result<ConviteDeAssinanteDto>[] respostas = [.. await Task.WhenAll(consultas.Select(ConsultarAsync))];

        respostas.Select(resposta => resposta.Errors).Should().AllBeEquivalentTo(respostas[0].Errors);
        respostas[0].Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.ConviteIndisponivel);
        await _cenario.Unidades.DidNotReceiveWithAnyArgs().ObterPorIdSemCacheAsync(default, default);
    }

    [Fact(DisplayName = "A consulta de quem casa mostra o nome, a unidade e a revisão a confirmar")]
    public async Task Consultar_ConviteValido_MostraONomeAUnidadeEARevisao()
    {
        PessoaCadastradaParaAssinar pessoa = Pendente();

        Result<ConviteDeAssinanteDto> resposta = await ConsultarAsync(Consulta(pessoa));

        resposta.Value.Should().Be(new ConviteDeAssinanteDto(NomeDaPessoa, _cenario.UnidadeDeOrigem.Nome, pessoa.Aceite.RevisaoAtual));
    }

    [Fact(DisplayName = "Revisão divergente só chega ao 412 para quem passou pelas conferências do convite")]
    public async Task Confirmar_RevisaoDivergente_SoParaQuemPassou()
    {
        PessoaCadastradaParaAssinar pessoa = Pendente();
        int revisaoVelha = pessoa.Aceite.RevisaoAtual - 1;

        Result quemPassou = await ConfirmarAsync(Tentativa(pessoa) with { RevisaoInformada = revisaoVelha });
        Result cpfDiferente = await ConfirmarAsync(Tentativa(Pendente()) with { CpfDaConta = OutroCpf, RevisaoInformada = revisaoVelha });
        Result outraConta = await ConfirmarAsync(Tentativa(PendenteDeOutraConta()) with { CodigoDaConta = "conta-outra", RevisaoInformada = 1 });

        quemPassou.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.PrecondicaoFalhou);
        cpfDiferente.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.ConviteIndisponivel);
        outraConta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.ConviteIndisponivel);
        pessoa.Aceite.JaAceitou.Should().BeFalse();
        await _cenario.Repositorio.DidNotReceive().AtualizarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem a revisão informada, quem passou pela busca do convite recebe precondição requerida e nada é gravado")]
    public async Task Confirmar_SemRevisao_DepoisDaBusca()
    {
        PessoaCadastradaParaAssinar pessoa = Pendente();

        Result resposta = await ConfirmarAsync(Tentativa(pessoa) with { FormaDoIfMatch = FormaDoIfMatch.Ausente, RevisaoInformada = null });

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.PrecondicaoRequerida);
        await _cenario.Repositorio.Received(1).ObterPorReferenciaDoConviteECpfAsync(pessoa.ReferenciaDoConvite, Arg.Any<Cpf>(), Arg.Any<CancellationToken>());
        await _cenario.Repositorio.DidNotReceive().AtualizarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "If-Match fora do formato, para quem passou pela busca do convite, responde precondição malformada e nada é gravado")]
    public async Task Confirmar_IfMatchMalformado_DepoisDaBusca()
    {
        PessoaCadastradaParaAssinar pessoa = Pendente();

        Result resposta = await ConfirmarAsync(Tentativa(pessoa) with { FormaDoIfMatch = FormaDoIfMatch.Malformada, RevisaoInformada = null });

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.PrecondicaoMalformada);
        await _cenario.Repositorio.DidNotReceive().AtualizarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Cabeçalho ausente ou malformado não muda a resposta de quem não passa pela busca: convite indisponível")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Confirmar_CausasDeIndisponibilidade_ComCabecalhoInvalido_MesmaResposta(bool malformado)
    {
        FormaDoIfMatch forma = malformado ? FormaDoIfMatch.Malformada : FormaDoIfMatch.Ausente;
        ConfirmarAceiteDeAssinanteCommand[] tentativas =
            [.. TentativasDeConviteIndisponivel().Select(t => t with { RevisaoInformada = null, FormaDoIfMatch = forma })];

        Result[] respostas = [.. await Task.WhenAll(tentativas.Select(ConfirmarAsync))];

        respostas.Should().OnlyContain(resposta => resposta.Errors[0].Error.Code == CadastroDeAssinantesErrorCodes.ConviteIndisponivel);
        respostas.Select(resposta => resposta.Errors).Should().AllBeEquivalentTo(respostas[0].Errors);
    }

    [Fact(DisplayName = "Confirmar vincula a conta, encerra o aviso em aberto e grava")]
    public async Task Confirmar_ConviteValido_VinculaAContaECancelaOAviso()
    {
        PessoaCadastradaParaAssinar pessoa = Pendente();
        Guid? avisoEmAberto = pessoa.AvisoDeAceiteEmAberto;
        avisoEmAberto.Should().NotBeNull();
        Guid aviso = avisoEmAberto.Value;

        Result resposta = await ConfirmarAsync(Tentativa(pessoa));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        pessoa.Aceite.Vigente.Should().BeTrue();
        pessoa.Aceite.VinculadoA(Emissor, Conta).Should().BeTrue();
        pessoa.AvisoDeAceiteEmAberto.Should().BeNull();
        _cenario.Registro.Cancelados.Should().Equal(aviso);
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await _cenario.Repositorio.Received(1).AtualizarAsync(pessoa, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Repetir a confirmação já feita dá a resposta de convite indisponível")]
    public async Task Confirmar_Repeticao_ConviteIndisponivel()
    {
        ConfirmarAceiteDeAssinanteCommand tentativa = Tentativa(Pendente());
        await ConfirmarAsync(tentativa);

        Result repeticao = await ConfirmarAsync(tentativa);

        repeticao.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.ConviteIndisponivel);
    }

    [Fact(DisplayName = "Conta já vinculada a outro cadastro, apontada pela restrição do banco, dá a resposta de convite indisponível")]
    public async Task Confirmar_ContaDeOutroCadastro_ConviteIndisponivel()
    {
        _cenario.UnitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<int>(
            new DbUpdateException(
                "violação sintética de teste",
                new PostgresException("violação sintética de teste", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation,
                    constraintName: RestricoesDoBanco.CadastroDeAssinantesConta))));

        Result resposta = await ConfirmarAsync(Tentativa(Pendente()));

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.ConviteIndisponivel);
        _cenario.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private ConfirmarAceiteDeAssinanteCommand[] TentativasDeConviteIndisponivel() =>
    [
        Tentativa(Pendente()) with { CpfDaConta = OutroCpf },
        Tentativa(Pendente()) with { Referencia = Guid.CreateVersion7() },
        Tentativa(Inativa()),
        Tentativa(Vigente()),
        Tentativa(PendenteDeOutraConta()) with { CodigoDaConta = "conta-outra" },
        Tentativa(Pendente()) with { Emissor = " " },
        Tentativa(Pendente()) with { CodigoDaConta = null },
    ];

    private static ConfirmarAceiteDeAssinanteCommand Tentativa(PessoaCadastradaParaAssinar pessoa) =>
        new(pessoa.ReferenciaDoConvite, CpfDaPessoa, Emissor, Conta, FormaDoIfMatch.Informada, pessoa.Aceite.RevisaoAtual);

    private static ConsultarConviteDeAssinanteQuery Consulta(PessoaCadastradaParaAssinar pessoa) =>
        new(pessoa.ReferenciaDoConvite, CpfDaPessoa, Emissor, Conta);

    private PessoaCadastradaParaAssinar Pendente() => Localizavel(_cenario.PessoaExistente());

    private PessoaCadastradaParaAssinar Inativa()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        pessoa.Desativar();
        return Localizavel(pessoa);
    }

    private PessoaCadastradaParaAssinar Vigente() => Localizavel(_cenario.PessoaExistente(comAceiteConfirmado: true));

    // Já aceitou pela conta e, depois da transferência, tem um aceite novo pendente: só a conta vinculada pode confirmar.
    private PessoaCadastradaParaAssinar PendenteDeOutraConta()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente(comAceiteConfirmado: true);
        pessoa.Transferir(_cenario.UnidadeDeDestino.Id);
        return Localizavel(pessoa);
    }

    private PessoaCadastradaParaAssinar Localizavel(PessoaCadastradaParaAssinar pessoa)
    {
        Cpf cpf = Cpf.Criar(CpfDaPessoa).Value ?? throw new InvalidOperationException("CPF de teste inválido.");
        _cenario.Repositorio.ObterPorReferenciaDoConviteECpfAsync(pessoa.ReferenciaDoConvite, cpf, Arg.Any<CancellationToken>()).Returns(pessoa);
        return pessoa;
    }

    private Task<Result> ConfirmarAsync(ConfirmarAceiteDeAssinanteCommand comando) =>
        ConfirmarAceiteDeAssinanteCommandHandler.Handle(
            comando, _cenario.Repositorio, _cenario.Convite, _cenario.UnitOfWork, _relogio, CancellationToken.None);

    private Task<Result<ConviteDeAssinanteDto>> ConsultarAsync(ConsultarConviteDeAssinanteQuery consulta) =>
        ConsultarConviteDeAssinanteQueryHandler.Handle(consulta, _cenario.Repositorio, _cenario.Convite, CancellationToken.None);
}
