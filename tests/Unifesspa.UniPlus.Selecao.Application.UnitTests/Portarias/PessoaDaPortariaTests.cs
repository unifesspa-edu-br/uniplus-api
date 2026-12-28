namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class PessoaDaPortariaTests
{
    [Fact]
    public async Task TrocarTermo_ComOTermoRecusado_LigaOArquivoNovoEPedeAVerificacao()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Recusado);
        TermoEnviadoNaInclusao novo = c.ComTermoAberto();

        (Result resposta, IEnumerable<object> mensagens) = await c.TrocaDeTermo.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, novo), CancellationToken.None);

        resposta.IsSuccess.Should().BeTrue();
        pessoa.TermoId.Should().Be(novo.Id);
        mensagens.Should().HaveCount(2);
        await c.Unidade.ReceivedWithAnyArgs(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task TrocarTermo_ComOTermoVerificado_RecusaENadaMuda()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        Guid? anterior = pessoa.TermoId;

        (Result resposta, IEnumerable<object> mensagens) = await c.TrocaDeTermo.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, c.ComTermoAberto()), CancellationToken.None);

        resposta.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.TermoNaoSubstituivel);
        pessoa.TermoId.Should().Be(anterior);
        mensagens.Should().BeEmpty();
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task AlterarContato_DePessoaQueConsta_Grava()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);

        Result resposta = await c.AlteracaoDeContato.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, "(94) 99999-0000", "maria@exemplo.test"), CancellationToken.None);

        resposta.IsSuccess.Should().BeTrue();
        await c.Contatos.ReceivedWithAnyArgs(1).GravarAsync(default!, default);
    }

    [Fact]
    public async Task AlterarContato_DePessoaRetiradaComTelefoneInvalido_DevolveAsDuasRecusas()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.Portaria.Retirar(pessoa.Id, new("emissor", "autora"), DateTimeOffset.UtcNow);

        Result resposta = await c.AlteracaoDeContato.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, "x", "maria@exemplo.test"), CancellationToken.None);

        resposta.Errors.Select(e => e.Error.Code).Should().Equal(
            PortariaErrorCodes.PessoaRetirada, PortariaErrorCodes.TelefoneInvalido);
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
    }

    [Fact]
    public async Task AlterarContato_ComAPessoaMudadaDeAnaliseDepoisDaTrava_RecusaSemGravar()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.Contatos.When(r => r.TravarAsync(Arg.Any<Guid>(), pessoa.Pessoa, Arg.Any<CancellationToken>()))
            .Do(_ => c.MudarDeAnalise(pessoa));

        Result resposta = await c.AlteracaoDeContato.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, "(94) 99999-0000", "maria@exemplo.test"), CancellationToken.None);

        resposta.Error!.Code.Should().Be(ConcorrenciaErrorCodes.Conflito);
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
        await c.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TrocarTermo_ComAPessoaMudadaDeAnaliseDepoisDaTrava_RecusaSemGravar()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Recusado);
        Guid? anterior = pessoa.TermoId;
        TermoEnviadoNaInclusao novo = c.ComTermoAberto();
        c.MudarDeAnaliseNaTrava(pessoa);

        (Result resposta, IEnumerable<object> mensagens) = await c.TrocaDeTermo.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, novo), CancellationToken.None);

        resposta.Error!.Code.Should().Be(ConcorrenciaErrorCodes.Conflito);
        pessoa.TermoId.Should().Be(anterior);
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task AlterarContato_DePessoaDeOutraPortaria_RespondeNaoEncontrada()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();

        Result resposta = await c.AlteracaoDeContato.Handle(
            new(c.Processo, c.Portaria.Id, Guid.NewGuid(), "(94) 99999-0000", "maria@exemplo.test"), CancellationToken.None);

        resposta.Error!.Code.Should().Be(PortariaErrorCodes.PessoaNaoEncontrada);
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
    }

    [Fact]
    public async Task ObterTermo_Verificado_DevolveOEnderecoDepoisDeRegistrarALeituraDaPessoa()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);

        Result<EnderecoDoTermoDto> resposta = await c.LeituraDoTermo.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id), CancellationToken.None);

        resposta.Value!.Url.AbsoluteUri.Should().Be("https://arquivos.test/termo");
        await c.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Any<Unifesspa.UniPlus.Authorization.Contracts.DecisaoPermitida>(), ResourceTiposSelecao.PessoaDaPortaria,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == pessoa.Id), false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ObterTermo_SemPermissaoDeDocumentoSensivel_NaoGeraEndereco()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.PodeVerDocumento = false;

        Result<EnderecoDoTermoDto> resposta = await c.LeituraDoTermo.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id), CancellationToken.None);

        resposta.IsFailure.Should().BeTrue();
        await c.Armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task AlterarContato_AlteradoAoMesmoTempo_RecusaPorConflito()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException());

        Result resposta = await c.AlteracaoDeContato.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, "(94) 99999-0000", "maria@exemplo.test"), CancellationToken.None);

        resposta.Error!.Code.Should().Be(PortariaErrorCodes.ContatoAlteradoAoMesmoTempo);
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task AlterarContato_RetiradaEnquantoAltera_NaoGrava()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.Contatos.When(r => r.TravarAsync(Arg.Any<Guid>(), pessoa.Pessoa, Arg.Any<CancellationToken>()))
            .Do(_ => c.Portaria.Remover(pessoa.Id));

        Result resposta = await c.AlteracaoDeContato.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, "(94) 99999-0000", "maria@exemplo.test"), CancellationToken.None);

        resposta.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.PessoaRetirada);
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
        await c.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
