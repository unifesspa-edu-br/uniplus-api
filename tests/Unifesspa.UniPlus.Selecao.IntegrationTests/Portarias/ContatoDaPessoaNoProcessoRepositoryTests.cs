namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

public sealed class ContatoDaPessoaNoProcessoRepositoryTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string Endereco = "institucional@instituicao.test";
    private static readonly PessoaDaBanca Pessoa = new("emissor", "conta");

    [Fact]
    public async Task Gravar_EmailInstitucional_CifraERecuperaOEndereco()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ContatoDaPessoaNoProcessoRepository repositorio = Repositorio(c);
        await GravarInstitucionalAsync(c, repositorio);
        byte[] cifrado = (await c.Contexto.Set<ContatoParaPortariaRecord>().AsNoTracking().SingleAsync(x => x.ProcessoSeletivoId == c.ProcessoId)).EmailInstitucionalCifrado!;
        Encoding.UTF8.GetString(cifrado).Should().NotContain(Endereco);
        (await DecifrarAsync(cifrado)).Should().Be(Endereco);
        (await repositorio.ListarAsync(c.ProcessoId, [Pessoa], default)).Single().EmailInstitucional.Should().BeNull();
    }

    [Fact]
    public async Task Gravar_ContatoSemEmailInstitucional_PreservaOEnderecoGravado()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ContatoDaPessoaNoProcessoRepository repositorio = Repositorio(c);
        await GravarInstitucionalAsync(c, repositorio);
        await repositorio.GravarAsync(Contato(c.ProcessoId, "novo@exemplo.test"), default);
        await c.Contexto.SaveChangesAsync();
        ContatoDaPessoaNoProcesso lido = (await repositorio.ListarAsync(c.ProcessoId, [Pessoa], default)).Single();
        lido.Email.Valor.Should().Be("novo@exemplo.test");
        byte[] cifrado = (await c.Contexto.Set<ContatoParaPortariaRecord>().AsNoTracking().SingleAsync(x => x.ProcessoSeletivoId == c.ProcessoId)).EmailInstitucionalCifrado!;
        (await DecifrarAsync(cifrado)).Should().Be(Endereco);
    }

    [Fact]
    public async Task GravarEmailInstitucional_ContatoExistente_PreservaTelefoneEEmailDeContato()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ContatoDaPessoaNoProcessoRepository repositorio = Repositorio(c);
        await repositorio.GravarAsync(Contato(c.ProcessoId, "contato@exemplo.test"), default);
        await c.Contexto.SaveChangesAsync();
        c.Contexto.ChangeTracker.Clear();
        ContatoParaPortariaRecord antes = await RegistroAsync(c);
        bool gravado = await repositorio.GravarEmailInstitucionalAsync(c.ProcessoId, Pessoa, Email.Criar(Endereco).Value!, default);
        await c.Contexto.SaveChangesAsync();
        ContatoParaPortariaRecord depois = await RegistroAsync(c);
        gravado.Should().BeTrue();
        depois.TelefoneCifrado.Should().Equal(antes.TelefoneCifrado);
        depois.EmailCifrado.Should().Equal(antes.EmailCifrado);
        Encoding.UTF8.GetString(depois.EmailInstitucionalCifrado!).Should().NotContain(Endereco);
        (await DecifrarAsync(depois.EmailInstitucionalCifrado!)).Should().Be(Endereco);
    }

    [Fact]
    public async Task GravarEmailInstitucional_SemContato_DevolveFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        bool gravado = await Repositorio(c).GravarEmailInstitucionalAsync(c.ProcessoId, Pessoa, Email.Criar(Endereco).Value!, default);
        gravado.Should().BeFalse();
        (await c.Contexto.Set<ContatoParaPortariaRecord>().AnyAsync(x => x.ProcessoSeletivoId == c.ProcessoId)).Should().BeFalse();
    }

    private static Task<ContatoParaPortariaRecord> RegistroAsync(CenarioDeDesignacaoParaAutorizacao c) =>
        c.Contexto.Set<ContatoParaPortariaRecord>().AsNoTracking().SingleAsync(x => x.ProcessoSeletivoId == c.ProcessoId);

    private static async Task GravarInstitucionalAsync(CenarioDeDesignacaoParaAutorizacao c, ContatoDaPessoaNoProcessoRepository repositorio)
    {
        ContatoDaPessoaNoProcesso contato = Contato(c.ProcessoId, "contato@exemplo.test");
        contato.GravarEmailInstitucional(Email.Criar(Endereco).Value!);
        await repositorio.GravarAsync(contato, default);
        await c.Contexto.SaveChangesAsync();
        c.Contexto.ChangeTracker.Clear();
    }

    private static ContatoDaPessoaNoProcesso Contato(Guid processo, string email) =>
        ContatoDaPessoaNoProcesso.Criar(processo, Pessoa, ContatoInformado.Criar("(94) 99999-0000", email).Value!);

    private static ContatoDaPessoaNoProcessoRepository Repositorio(CenarioDeDesignacaoParaAutorizacao c)
    {
        return new(c.Contexto, Cifra());
    }

    private static async Task<string> DecifrarAsync(byte[] cifrado) =>
        Encoding.UTF8.GetString(await Cifra().DecryptAsync(SelecaoEncryptionKeys.ContatosAesGcm, cifrado, default));

    private static IUniPlusEncryptionService Cifra()
    {
        ServiceCollection servicos = new();
        servicos.AddLogging();
        servicos.AddUniPlusEncryption(configure: options => { options.Provider = "local"; options.LocalKey = Convert.ToBase64String(new byte[32]); });
        return servicos.BuildServiceProvider().GetRequiredService<IUniPlusEncryptionService>();
    }
}
