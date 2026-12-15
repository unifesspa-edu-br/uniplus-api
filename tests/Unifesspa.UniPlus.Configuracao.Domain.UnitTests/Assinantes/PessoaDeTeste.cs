namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Assinantes;

using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class PessoaDeTeste
{
    internal const string NomeDaPessoa = "Fulana de Tal";
    internal const string CpfDaPessoa = "52998224725";
    internal const string EmailDaPessoa = "fulana.de.tal@exemplo.test";
    internal const string TelefoneDaPessoa = "(94) 99999-0000";
    internal const string Emissor = "https://identidade.exemplo.test/realms/uniplus";
    internal const string Conta = "conta-0001";

    internal static readonly Guid UnidadeA = Guid.CreateVersion7();
    internal static readonly Guid UnidadeB = Guid.CreateVersion7();
    internal static readonly DateTimeOffset Instante = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    internal static PessoaCadastradaParaAssinar Nova() =>
        PessoaCadastradaParaAssinar.Cadastrar(
            NomeDaPessoa,
            Cpf.Criar(CpfDaPessoa).ValorEsperado(),
            Email.Criar(EmailDaPessoa).ValorEsperado(),
            Telefone.Criar(TelefoneDaPessoa).ValorEsperado(),
            UnidadeA, Guid.CreateVersion7()).ValorEsperado();

    internal static PessoaCadastradaParaAssinar ComAceiteConfirmado()
    {
        PessoaCadastradaParaAssinar pessoa = Nova();
        pessoa.ConfirmarAceite(Emissor, Conta, pessoa.Aceite.RevisaoAtual, Instante);
        return pessoa;
    }
}
