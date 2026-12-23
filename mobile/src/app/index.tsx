import Login from './login';

/**
 * Açılış adresi yalnızca oturum kapalıyken erişilebilir (bkz. _layout) ve giriş ekranını gösterir. Burada <Redirect>
 * kullanılmaz: oturum durumu değişirken yönlendirme, hedef ekran henüz açılmadan çalışıp kayboluyor ve ekran boş kalıyordu.
 */
export default function Index() {
  return <Login />;
}
