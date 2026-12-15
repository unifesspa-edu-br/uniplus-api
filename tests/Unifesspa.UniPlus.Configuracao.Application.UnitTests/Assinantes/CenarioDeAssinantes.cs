namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As portas dos handlers de assinantes e a pessoa fictícia do portal, com a unidade de origem ativa e o convite apontando
/// para um endereço de teste.
/// </summary>
internal sealed class CenarioDeAssinantes
{
    internal const string NomeDaPessoa = "Fulana de Tal";
    internal const string CpfDaPessoa = "52998224725";
    internal const string EmailDaPessoa = "fulana.de.tal@exemplo.test";
    internal const string TelefoneDaPessoa = "(94) 99999-0000";
    internal const string Emissor = "https://identidade.exemplo.test/realms/uniplus";
    internal const string Conta = "conta-0001";
    internal const string EnderecoDoConvite = "https://uniplus.exemplo.test/assinantes/aceite";

    internal CenarioDeAssinantes()
    {
        Unidades.ObterPorIdSemCacheAsync(UnidadeDeOrigem.Id, Arg.Any<CancellationToken>()).Returns(UnidadeDeOrigem);
        Convite = new(Unidades, Registro, Options.Create(new OpcoesDoConviteDeAssinante { BaseUrl = EnderecoDoConvite }));
    }

    internal UnidadeView UnidadeDeOrigem { get; } = Unidade("Centro de Processos Seletivos");

    internal UnidadeView UnidadeDeDestino { get; } = Unidade("Coordenação de Ingresso");

    internal IRepositorioDosAssinantes Repositorio { get; } = Substitute.For<IRepositorioDosAssinantes>();

    internal IUnidadeReader Unidades { get; } = Substitute.For<IUnidadeReader>();

    internal IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

    internal RegistroDeEmailsDeTeste Registro { get; } = new();

    internal ConviteDeAceiteDoAssinante Convite { get; }

    internal static Guid AvisoEmAberto(PessoaCadastradaParaAssinar pessoa) =>
        pessoa.AvisoDeAceiteEmAberto ?? throw new InvalidOperationException("O cadastro de teste deveria ter aviso em aberto.");

    internal static PessoaCadastradaParaAssinar NovaPessoa(Guid unidadeId) =>
        PessoaCadastradaParaAssinar.Cadastrar(
            NomeDaPessoa,
            Cpf.Criar(CpfDaPessoa).ValorEsperado(),
            Email.Criar(EmailDaPessoa).ValorEsperado(),
            Telefone.Criar(TelefoneDaPessoa).ValorEsperado(),
            unidadeId, Guid.CreateVersion7()).ValorEsperado();

    /// <summary>Pessoa cadastrada na unidade de origem e localizável por identificador, com o aviso de cadastro em aberto.</summary>
    internal PessoaCadastradaParaAssinar PessoaExistente(bool comAceiteConfirmado = false)
    {
        PessoaCadastradaParaAssinar pessoa = NovaPessoa(UnidadeDeOrigem.Id);
        pessoa.RegistrarAvisoDeAceite(Guid.CreateVersion7());
        if (comAceiteConfirmado)
        {
            pessoa.ConfirmarAceite(Emissor, Conta, pessoa.Aceite.RevisaoAtual, DateTimeOffset.UtcNow);
        }

        Repositorio.ObterPorIdNaUnidadeAsync(pessoa.Id, UnidadeDeOrigem.Id, Arg.Any<CancellationToken>()).Returns(pessoa);
        return pessoa;
    }

    internal void AtivarUnidadeDeDestino() =>
        Unidades.ObterPorIdSemCacheAsync(UnidadeDeDestino.Id, Arg.Any<CancellationToken>()).Returns(UnidadeDeDestino);

    private static UnidadeView Unidade(string nome) =>
        new(Guid.CreateVersion7(), "UNID", "0001", "unidade", nome, null, "ADMINISTRATIVA", false, null);
}
