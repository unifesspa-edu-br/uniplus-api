namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes.CenarioDeAssinantes;

/// <summary>As ações da gestão sobre um cadastro existente: precondição, unidade da rota, aviso do convite e recusas de situação.</summary>
public sealed class AcoesDaGestaoDeAssinantesTests
{
    private readonly CenarioDeAssinantes _cenario = new();

    [Fact(DisplayName = "Sem a versão esperada a ação responde precondição requerida antes de ler o cadastro")]
    public async Task Desativar_SemVersaoEsperada_NaoLeOCadastro()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();

        (Result<AssinanteDto> resposta, _) = await DesativarAsync(pessoa, versaoEsperada: null);

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.PrecondicaoRequerida);
        await _cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterPorIdNaUnidadeAsync(default, default, default);
    }

    [Fact(DisplayName = "If-Match malformado é recusado antes de ler o cadastro")]
    public async Task Desativar_IfMatchMalformado_NaoLeOCadastro()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        (Result<AssinanteDto> resposta, _) = await DesativarAssinanteCommandHandler.Handle(
            new(_cenario.UnidadeDeOrigem.Id, pessoa.Id, new(FormaDoIfMatch.Malformada, null)),
            _cenario.Repositorio, _cenario.Convite, _cenario.UnitOfWork, CancellationToken.None);

        resposta.Errors.Should().BeEquivalentTo(Result<AssinanteDto>.Failure(RecusasDoCadastroDeAssinantes.PrecondicaoMalformada).Errors);
        await _cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterPorIdNaUnidadeAsync(default, default, default);
    }

    [Fact(DisplayName = "Versão esperada diferente da gravada responde precondição falhou e não altera o cadastro")]
    public async Task Desativar_VersaoDivergente_PrecondicaoFalhou()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();

        (Result<AssinanteDto> resposta, _) = await DesativarAsync(pessoa, pessoa.VersaoDoCadastro + 1);

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.PrecondicaoFalhou);
        pessoa.Ativa.Should().BeTrue();
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await _cenario.Repositorio.DidNotReceive().AtualizarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Cadastro de outra unidade responde o mesmo «não existe» de quem não existe")]
    public async Task Desativar_CadastroDeOutraUnidade_NaoEncontrado()
    {
        PessoaCadastradaParaAssinar pessoa = NovaPessoa(Guid.CreateVersion7());

        (Result<AssinanteDto> resposta, _) = await DesativarAsync(pessoa, pessoa.VersaoDoCadastro);

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.NaoEncontrado);
    }

    [Fact(DisplayName = "Desativar conserva o aceite, soma a versão e não envia aviso")]
    public async Task Desativar_PessoaAtiva_DesativaSemAviso()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente(comAceiteConfirmado: true);

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await DesativarAsync(pessoa, pessoa.VersaoDoCadastro);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        pessoa.Ativa.Should().BeFalse();
        pessoa.Aceite.JaAceitou.Should().BeTrue();
        mensagens.Should().BeEmpty();
        await _cenario.Repositorio.Received(1).AtualizarAsync(pessoa, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Desativar cancela o aviso em aberto antes de atualizar o cadastro")]
    public async Task Desativar_AvisoEmAberto_CancelaAntesDeAtualizar()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        Guid aviso = AvisoEmAberto(pessoa);
        _cenario.Repositorio.AtualizarAsync(pessoa, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _cenario.Registro.Cancelados.Should().Equal(aviso);
            return Task.CompletedTask;
        });
        (Result<AssinanteDto> resposta, _) = await DesativarAsync(pessoa, pessoa.VersaoDoCadastro);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        _cenario.Registro.Cancelados.Should().Equal(aviso);
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Desativar pessoa já inativa é recusado sem cancelar o aviso")]
    public async Task Desativar_PessoaJaInativa_RecusaSemCancelarAviso()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        pessoa.Desativar();
        Guid aviso = AvisoEmAberto(pessoa);

        (Result<AssinanteDto> resposta, _) = await DesativarAsync(pessoa, pessoa.VersaoDoCadastro);

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.PessoaJaInativa);
        _cenario.Registro.Cancelados.Should().BeEmpty();
        AvisoEmAberto(pessoa).Should().Be(aviso);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "Desativar não captura o conflito de concorrência: a exceção segue para a resposta 409 global")]
    public async Task Desativar_ConflitoDeConcorrencia_Propaga()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        _cenario.UnitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<int>(new DbUpdateConcurrencyException()));

        Func<Task> acao = () => DesativarAsync(pessoa, pessoa.VersaoDoCadastro);

        await acao.Should().ThrowAsync<DbUpdateConcurrencyException>();
        _cenario.UnitOfWork.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Reenviar o convite cancela o pedido anterior e envia um novo")]
    public async Task Reenviar_AceitePendente_CancelaOAnteriorEEnviaONovo()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        Guid anterior = AvisoEmAberto(pessoa);

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await ReenviarAsync(pessoa);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        _cenario.Registro.Cancelados.Should().Equal(anterior);
        Guid novoAviso = AvisoEmAberto(pessoa);
        novoAviso.Should().NotBe(anterior);
        mensagens.Should().ContainSingle().Which.Should().BeOfType<EntregarEmail>().Which.Referencia.Should().Be(novoAviso);
        await _cenario.Repositorio.Received(1).AtualizarAsync(pessoa, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Reenviar prepara o aviso antes de atualizar e salvar o cadastro")]
    public async Task Reenviar_AceitePendente_PreparaAntesDeAtualizarESalvar()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        Guid avisoAnterior = pessoa.AvisoDeAceiteEmAberto.GetValueOrDefault();
        _cenario.Repositorio.AtualizarAsync(pessoa, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _cenario.Registro.Cancelados.Should().ContainSingle().Which.Should().Be(avisoAnterior);
            pessoa.AvisoDeAceiteEmAberto.Should().NotBe(avisoAnterior);
            return Task.CompletedTask;
        });
        await ReenviarAsync(pessoa);
        Received.InOrder(() => { _ = _cenario.Repositorio.AtualizarAsync(pessoa, Arg.Any<CancellationToken>()); _ = _cenario.UnitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()); });
    }

    [Fact(DisplayName = "Reenviar o convite de quem já tem o aceite vigente é recusado sem aviso")]
    public async Task Reenviar_AceiteVigente_Recusa()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente(comAceiteConfirmado: true);

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await ReenviarAsync(pessoa);

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.ConviteSemPendencia);
        mensagens.Should().BeEmpty();
        _cenario.Registro.Cancelados.Should().BeEmpty();
        await _cenario.Repositorio.DidNotReceive().AtualizarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Transferir pessoa ativa com o aceite vigente envia o convite da unidade de destino")]
    public async Task Transferir_AtivaComAceiteVigente_AvisaMesmoAssim()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente(comAceiteConfirmado: true);
        _cenario.AtivarUnidadeDeDestino();

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await TransferirAsync(pessoa, _cenario.UnidadeDeDestino.Id);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        pessoa.UnidadeId.Should().Be(_cenario.UnidadeDeDestino.Id);
        pessoa.AceitePendente.Should().BeTrue();
        mensagens.Should().ContainSingle();
        _cenario.Registro.Emails.Should().ContainSingle().Which.CorpoTexto.Should().Contain(_cenario.UnidadeDeDestino.Nome);
        await _cenario.Repositorio.Received(1).AtualizarAsync(pessoa, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Transferir pessoa inativa não prepara nem envia aviso")]
    public async Task Transferir_PessoaInativa_TransfereSemAviso()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        pessoa.Desativar();
        _cenario.AtivarUnidadeDeDestino();
        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await TransferirAsync(pessoa, _cenario.UnidadeDeDestino.Id);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        pessoa.UnidadeId.Should().Be(_cenario.UnidadeDeDestino.Id);
        mensagens.Should().BeEmpty();
        _cenario.Registro.Cancelados.Should().BeEmpty();
        _cenario.Registro.Emails.Should().BeEmpty();
        await _cenario.Repositorio.Received(1).AtualizarAsync(pessoa, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Transferir para unidade que não está ativa recusa e deixa o cadastro onde estava")]
    public async Task Transferir_DestinoNaoAtivo_Recusa()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await TransferirAsync(pessoa, Guid.CreateVersion7());

        resposta.Errors.Should().ContainSingle().Which.Field.Should().Be("unidadeDeDestinoId");
        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.UnidadeNaoAtiva);
        pessoa.UnidadeId.Should().Be(_cenario.UnidadeDeOrigem.Id);
        mensagens.Should().BeEmpty();
        await _cenario.Repositorio.DidNotReceive().AtualizarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Reativar abre um aceite novo e envia o convite")]
    public async Task Reativar_PessoaInativa_AvisaEAbreAceiteNovo()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente(comAceiteConfirmado: true);
        pessoa.Desativar();

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await ReativarAsync(pessoa);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        pessoa.AceitePendente.Should().BeTrue();
        mensagens.Should().ContainSingle();
        await _cenario.Repositorio.Received(1).AtualizarAsync(pessoa, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Reativar quem já está ativo é recusado sem aviso")]
    public async Task Reativar_PessoaAtiva_Recusa()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await ReativarAsync(pessoa);

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.PessoaJaAtiva);
        mensagens.Should().BeEmpty();
        await _cenario.Repositorio.DidNotReceive().AtualizarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Remover quem nunca aceitou remove o cadastro e cancela o aviso em aberto")]
    public async Task Remover_QuemNuncaAceitou_RemoveECancelaOAviso()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        Guid aviso = AvisoEmAberto(pessoa);

        Result resultado = await RemoverAsync(pessoa);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        _cenario.Repositorio.Received(1).Remover(pessoa);
        await _cenario.Repositorio.DidNotReceive().AtualizarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
        _cenario.Registro.Cancelados.Should().Equal(aviso);
    }

    [Fact(DisplayName = "Remover quem já aceitou é recusado e o cadastro fica")]
    public async Task Remover_QuemJaAceitou_Recusa()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente(comAceiteConfirmado: true);

        Result resultado = await RemoverAsync(pessoa);

        resultado.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.RemocaoDeQuemJaAceitou);
        _cenario.Repositorio.DidNotReceive().Remover(Arg.Any<PessoaCadastradaParaAssinar>());
    }

    private Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> DesativarAsync(PessoaCadastradaParaAssinar pessoa, int? versaoEsperada) =>
        DesativarAssinanteCommandHandler.Handle(
            new(_cenario.UnidadeDeOrigem.Id, pessoa.Id, versaoEsperada is { } numero ? new(FormaDoIfMatch.Informada, numero) : default), _cenario.Repositorio, _cenario.Convite, _cenario.UnitOfWork, CancellationToken.None);

    private Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> ReenviarAsync(PessoaCadastradaParaAssinar pessoa) =>
        ReenviarConviteDoAssinanteCommandHandler.Handle(
            new(_cenario.UnidadeDeOrigem.Id, pessoa.Id, new(FormaDoIfMatch.Informada, pessoa.VersaoDoCadastro)), _cenario.Repositorio, _cenario.Convite, _cenario.UnitOfWork, CancellationToken.None);

    private Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> ReativarAsync(PessoaCadastradaParaAssinar pessoa) =>
        ReativarAssinanteCommandHandler.Handle(
            new(_cenario.UnidadeDeOrigem.Id, pessoa.Id, new(FormaDoIfMatch.Informada, pessoa.VersaoDoCadastro)), _cenario.Repositorio, _cenario.Convite, _cenario.UnitOfWork, CancellationToken.None);

    private Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> TransferirAsync(PessoaCadastradaParaAssinar pessoa, Guid destino) =>
        TransferirAssinanteCommandHandler.Handle(
            new(_cenario.UnidadeDeOrigem.Id, pessoa.Id, new(FormaDoIfMatch.Informada, pessoa.VersaoDoCadastro), destino), _cenario.Repositorio, _cenario.Convite, _cenario.UnitOfWork, CancellationToken.None);

    private Task<Result> RemoverAsync(PessoaCadastradaParaAssinar pessoa) =>
        RemoverAssinanteCommandHandler.Handle(
            new(_cenario.UnidadeDeOrigem.Id, pessoa.Id, new(FormaDoIfMatch.Informada, pessoa.VersaoDoCadastro)), _cenario.Repositorio, _cenario.Convite, _cenario.UnitOfWork, CancellationToken.None);
}
