namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>O que a proposta guarda de cada voto.</summary>
public sealed class VotoDoJulgamentoTests
{
    private readonly JulgamentoDeTeste _teste = new();
    private readonly PropostaDoJulgamento _proposta;

    public VotoDoJulgamentoTests() => _proposta = _teste.Propor();

    [Fact(DisplayName = "O voto guarda a proposta, o lugar, a função, a pessoa e o instante")]
    public void Votar_GuardaDeQuemEDeOnde()
    {
        VotoDoJulgamento voto = _teste.Votar(_teste.Vice, Favoravel).Value!;

        voto.Should().BeEquivalentTo(new
        {
            PropostaId = _proposta.Id,
            LugarId = _teste.Vice.Id,
            NumeroNoLugar = 1,
            DesignacaoDeQuemVotouId = _teste.Vice.Id,
            FuncaoDoVoto = FuncaoNaBanca.VicePresidencia,
            Sentido = (SentidoDoMotivo?)Favoravel,
            RegistradoPorEmissor = "emissor",
            RegistradoPorContaId = "vice",
            RegistradoEm = BancaDeTeste.Dia(2),
        });
    }

    [Fact]
    public void Votos_NoMesmoInstante_SeguemAOrdemDeRegistroEDeixamONaoGravadoPorUltimo()
    {
        VotoDoJulgamento primeiroNaLista = _teste.Votar(_teste.Presidencia, Favoravel).Value!;
        VotoDoJulgamento primeiroGravado = _teste.Votar(_teste.Integrante, Favoravel).Value!;
        VotoDoJulgamento naoGravado = _teste.Votar(_teste.Vice, Favoravel).Value!;
        using ContextoDosVotos contexto = new();
        contexto.Entry(primeiroNaLista).Property(static voto => voto.OrdemDeRegistro).CurrentValue = 2;
        contexto.Entry(primeiroGravado).Property(static voto => voto.OrdemDeRegistro).CurrentValue = 1;

        _proposta.Votos.Should().Equal(primeiroGravado, primeiroNaLista, naoGravado);
    }

    [Fact(DisplayName = "Quem passa a votar por outro lugar deixa no anterior um registro sem sentido, e o devolvido é o do voto")]
    public void Votar_PorOutroLugar_GuardaOsDoisRegistros()
    {
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);
        _teste.Banca.Substituir(_teste.Vice, _teste.Suplente, 3, 6);
        _teste.Votar(_teste.Suplente, Favoravel);

        VotoDoJulgamento voto = _teste.Votar(_teste.Suplente, Favoravel, dia: 4).Value!;

        voto.LugarId.Should().Be(_teste.Vice.Id);
        _proposta.Votos.Select(registro => (registro.LugarId, registro.NumeroNoLugar, registro.Sentido, registro.DeixouOLugar)).Should().Equal(
            (_teste.Integrante.Id, 1, Favoravel, false), (_teste.Integrante.Id, 2, null, true), (_teste.Vice.Id, 1, Favoravel, false));
    }

    private sealed class ContextoDosVotos : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseNpgsql("Host=localhost;Database=teste");

        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<VotoDoJulgamento>();
    }
}
